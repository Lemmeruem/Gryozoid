using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Менеджер циклов пролога:
///   • Управляет циклом, статами и защитой от повтора залов.
///   • Телепортация игрока на спавн в R0 при сбросе/смерти (через CharacterController.enabled = false).
///   • 30-секундный таймер тревоги/зачистки коридора при freeTimeActions == 0.
///   • Закрытие всех дверей при смене цикла и ликвидации.
///   • Пошаговое прохождение: испытание (trialCompletedThisCycle) -> возврат в R0 -> сон в капсуле -> новый цикл.
/// </summary>
public class CycleManager : MonoBehaviour
{
    public static CycleManager Instance { get; private set; }

    [Header("Игрок и спавн")]
    public Transform playerTransform;
    public Vector3 spawnPosition = new Vector3(0f, 1f, 3.2f);

    [Header("Состояние цикла")]
    public RunState State = new RunState();

    public int maxCycles = 6;

    // Свойства для обратной совместимости (чтение из State)
    public int cycle => State.cycleIndex;
    public int CurrentCycle => State.cycleIndex;
    public PlayerStats stats => State.stats;
    public System.Random RunRandom => _rng;
    public Hall currentHall => State.currentHall;
    public bool trialCompletedThisCycle => State.trialCompletedThisCycle;
    public bool hallCompletedThisCycle => State.trialCompletedThisCycle;
    public int freeTimeActions => State.freeTimePoints;
    public bool isAlarmActive => State.alarm.state == AlarmState.Active;
    public float alarmTimer => State.alarm.remaining;
    public bool pendingPurge => State.alarm.state == AlarmState.PendingAfterDialog;
    public bool IsAlarmOrWarning => State.alarm.state == AlarmState.Active || State.alarm.state == AlarmState.PendingAfterDialog;

    [Header("Конфигурация")]
    public GameConfig gameConfig;

    [Tooltip("Длительность отсчёта зачистки после закрытия последнего диалога, секунды (fallback).")]
    public float alarmDuration = 30f;

    /// <summary>Активна ли сейчас тревога / сирена зачистки коридора.</summary>
    public bool IsPurgeActive => State.alarm.state == AlarmState.Active;

    /// <summary>Обновить текущую фазу дня на основе состояния тревоги и испытания (SPEC_01.md §4).</summary>
    /// <remarks>
    /// Фаза Trial выставляется по флагу _trialActive, который поднимается через NotifyTrialStarted()
    /// (CARD-009) при фактическом старте испытания, а не выводится из прочих флагов.
    /// </remarks>
    void UpdateDayPhase()
    {
        // CARD-009: активное испытание имеет приоритет — тревоги в зале нет (SPEC_01 §4).
        if (_trialActive)
        {
            State.phase = DayPhase.Trial;
            return;
        }

        if (State.alarm.state == AlarmState.Active)
        {
            State.phase = State.trialCompletedThisCycle ? DayPhase.EveningAlarm : DayPhase.MorningAlarm;
        }
        else if (State.trialCompletedThisCycle)
        {
            State.phase = DayPhase.EveningFree;
        }
        else if (State.alarm.state == AlarmState.PendingAfterDialog)
        {
            State.phase = State.trialCompletedThisCycle ? DayPhase.EveningAlarm : DayPhase.MorningAlarm;
        }
        else
        {
            State.phase = State.trialCompletedThisCycle ? DayPhase.EveningFree : DayPhase.MorningFree;
        }
    }

    /// <summary>Уведомление о старте испытания (вызывается контроллерами/HallEntryTrigger при BeginTrial).
    /// Переводит фазу в DayPhase.Trial, не давая внешним скриптам писать в State.phase напрямую.</summary>
    public void NotifyTrialStarted()
    {
        _trialActive = true;
        Debug.Log("CycleManager: испытание запущено — фаза DayPhase.Trial.");
    }

    /// <summary>Регистрация HallDoorsController (вместо FindObjectsByType — CARD-010).</summary>
    public void RegisterHallDoors(HallDoorsController doors)
    {
        _hallDoors = doors;
    }

    /// <summary>Игрок вышел из пройденного зала в коридор R2 — запираем дверь (CARD-010).</summary>
    public void NotifyCompletedHallExited()
    {
        if (!State.trialCompletedThisCycle)
            return;

        Debug.Log("CycleManager: игрок покинул пройденный зал " + State.currentHall + " — дверь запирается.");
        if (CompletedHallExited != null)
            CompletedHallExited.Invoke(State.currentHall);
    }

    /// <summary>Находится ли мировая точка у двери указанного зала (CARD-010).
    /// Сравнение по горизонтали (XZ): позиция триггера и двери различаются по Y.</summary>
    public bool IsHallDoorAt(Vector3 worldPosition, Hall hall, float tolerance = 2f)
    {
        if (_hallDoors == null)
            return false;

        Door door = _hallDoors.GetDoorFor(hall);
        if (door == null)
            return false;

        Vector3 a = door.transform.position;
        Vector2 aXZ = new Vector2(a.x, a.z);
        Vector2 bXZ = new Vector2(worldPosition.x, worldPosition.z);
        return Vector2.Distance(aXZ, bXZ) <= tolerance;
    }

    [Header("Освещение R1")]
    public Light r1Light;
    public Color normalLightColor = new Color(0.9f, 0.9f, 0.95f);
    public Color alarmLightColor = new Color(0.8f, 0.1f, 0.1f);

    [Header("Отладка и интерфейс")]
    public bool showDebugHud = true;

    public event Action<Hall> HallSelected;
    public event Action<Hall> CompletedHallExited;
    public event Action<int> CycleStarted;
    public event Action RunEnded;
    public event Action<NpcId, NpcStatus> NpcStatusChanged;

    /// <summary>Ссылка на контроллер дверей R2, зарегистрированная им самим (CARD-010).</summary>
    HallDoorsController _hallDoors;

    int _subjectNumber = 0;
    System.Random _rng = new System.Random();
    GameConfig _fallbackConfig;
    bool _forcedHallIsPlaceholder = false;
    bool _trialActive = false;
    GUIStyle _devHudStyle;
    GUIStyle _npcOverlayStyle;

    // Экранные сообщения (субтитры ИИ, NPC, шкафчика, тревоги)
    string _currentMessage = "";
    float _messageTimer = 0f;
    GUIStyle _subtitleStyle;
    GUIStyle _alarmStyle;
    GUIStyle _failNoticeStyle;
    string _failNotice = "";
    float _failNoticeTimer = 0f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        FindPlayerIfNeeded();

        if (r1Light == null)
        {
            var go = GameObject.Find("R1_Light");
            if (go != null)
                r1Light = go.GetComponent<Light>();
        }

        EnsureGameConfigLinked();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // Автопривязка GameConfig при изменении компонента в инспекторе (только в редакторе).
        if (gameConfig == null)
            EnsureGameConfigLinked();
    }
#endif

    /// <summary>Автоподгрузка ассета Assets/GameConfig.asset, если ссылка не назначена.</summary>
    void EnsureGameConfigLinked()
    {
        if (gameConfig != null)
            return;

#if UNITY_EDITOR
        gameConfig = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/GameConfig.asset");
        if (gameConfig == null)
            Debug.LogWarning("CycleManager: Assets/GameConfig.asset не найден — используются значения по умолчанию из кода.");
#else
        // В билде ассет должен быть привязан в сцене; иначе fallback-значения.
#endif
    }

    void Start()
    {
        StartNewRun();
    }

    void Update()
    {
        UpdateDayPhase();
        HandleDebugHallKeys();

        // Таймер обычных экранных субтитров
        if (_messageTimer > 0f)
        {
            _messageTimer -= Time.deltaTime;
            if (_messageTimer <= 0f)
            {
                _currentMessage = "";
                _messageTimer = 0f;
            }
        }

        // Таймер плашки ликвидации
        if (_failNoticeTimer > 0f)
        {
            _failNoticeTimer -= Time.deltaTime;
            if (_failNoticeTimer <= 0f)
            {
                _failNotice = "";
                _failNoticeTimer = 0f;
            }
        }

        // 30-секундный таймер тревоги
        if (State.alarm.state == AlarmState.Active && State.alarm.remaining > 0f)
        {
            State.alarm.remaining -= Time.deltaTime;
            if (State.alarm.remaining <= 0f)
            {
                Debug.LogWarning("ИИ: 30 секунд истекли! Патруль ликвидировал подопытного.");
                TransitionAlarm(AlarmState.Idle, "таймер тревоги вышел (патруль ликвидировал подопытного)");
                CompleteCycleFail();
            }
        }
    }

    /// <summary>Отладочное переключение активного зала на лету (до входа в зал).
    /// Dev-подсказка и метка зала-заглушки отображаются на HUD (SPEC_02 §4.2, §4.3).</summary>
    void HandleDebugHallKeys()
    {
        if (State.trialCompletedThisCycle)
            return; // испытание уже пройдено — не даём переключать

        if (Input.GetKeyDown(KeyCode.F5))
            ForceSelectHall(Hall.Press);
        else if (Input.GetKeyDown(KeyCode.F6))
            ForceSelectHall(Hall.Tribunal);
        else if (Input.GetKeyDown(KeyCode.F7))
            ForceSelectHall(Hall.Amphitheater);
        else if (Input.GetKeyDown(KeyCode.F8))
            ForceSelectHall(Hall.Labyrinth);
    }

    /// <summary>Принудительный выбор зала через dev-панель (SPEC_02 §4).
    /// Записывает выбор в hallHistory с forced = true, не сбрасывая историю.
    /// Зал вне enabledHalls разрешён только в dev-режиме (редактор / dev-сборка).</summary>
    void ForceSelectHall(Hall hall)
    {
        if (!IsHallEnabled(hall) && !IsDevMode())
        {
            Debug.LogWarning("ForceSelectHall: зал " + hall + " выключен в enabledHalls и недоступен вне dev-режима — выбор заблокирован.");
            return;
        }

        State.hallHistory.Add(new HallHistoryEntry(hall, true));
        State.currentHall = hall;
        _forcedHallIsPlaceholder = !IsHallEnabled(hall);

        Debug.Log("DEBUG: принудительно выбран зал " + hall +
                  (_forcedHallIsPlaceholder ? " (зал-заглушка, вне enabledHalls)" : ""));
        if (HallSelected != null)
            HallSelected.Invoke(State.currentHall);
    }

    /// <summary>Входит ли зал в GameConfig.enabledHalls.</summary>
    bool IsHallEnabled(Hall hall)
    {
        GameConfig cfg = ResolveGameConfig();
        return cfg != null && cfg.enabledHalls != null && cfg.enabledHalls.Contains(hall);
    }

    /// <summary>Dev-режим: редактор или dev-сборка (SPEC_02 §4.2).</summary>
    static bool IsDevMode()
    {
#if UNITY_EDITOR
        return true;
#else
        return Debug.isDebugBuild;
#endif
    }

    void FindPlayerIfNeeded()
    {
        if (playerTransform == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p != null) playerTransform = p.transform;
        }
    }

    /// <summary>Безопасная телепортация игрока на точку спавна в R0 с отключением CharacterController.</summary>
    public void TeleportPlayerToSpawn()
    {
        FindPlayerIfNeeded();

        if (playerTransform != null)
        {
            var cc = playerTransform.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            playerTransform.position = spawnPosition;
            playerTransform.rotation = Quaternion.Euler(0f, 0f, 0f); // лицом на север (к выходу из R0)

            if (cc != null) cc.enabled = true;
            Debug.Log("CycleManager: игрок телепортирован в R0 на позицию " + spawnPosition);
        }
        else
        {
            Debug.LogWarning("CycleManager: playerTransform не найден при попытке телепортации!");
        }
    }

    /// <summary>Принудительно закрывает все двери на сцене.</summary>
    public void CloseAllDoors()
    {
        Door[] doors = FindObjectsByType<Door>(FindObjectsSortMode.None);
        foreach (var d in doors)
        {
            if (d != null)
                d.Close(true);
        }
    }

    [ContextMenu("Начать новый забег")]
    public void StartNewRun()
    {
        State.cycleIndex = 1;
        _subjectNumber++;
        State.hallHistory.Clear();
        State.trialCompletedThisCycle = false;
        ResetNpcStatesForNewRun();
        ResetFreeTime();

        RunEnded?.Invoke();

        if (_subjectNumber == 1)
        {
            // Первый подопытный: фиксированный профиль из §2 техядра (с Resolve = 2,
            // чтобы после успешного завершения Tribunal в цикле 2 зал не залипал).
            State.stats.Set(Stat.Might,     5);
            State.stats.Set(Stat.Speed,     3);
            State.stats.Set(Stat.Intellect, 3);
            State.stats.Set(Stat.Charisma,  3);
            State.stats.Set(Stat.Resolve,   2);
            Debug.Log("Подопытный №1: фиксированный стартовый профиль (§2 техядра: Might=5, Spd=3, Int=3, Cha=3, Res=2).");
        }
        else
        {
            State.stats.Randomize();
            Debug.Log("Подопытный №" + _subjectNumber + ": случайный профиль.");
        }

        SelectHall();

        // SPEC_03: инициализация записей NPC по таблице GameConfig (до события — чтобы NpcDialogue
        // в OnCycleChanged уже видел корректные appearFromCycle).
        SyncNpcStatesFromConfig();

        if (CycleStarted != null)
            CycleStarted.Invoke(State.cycleIndex);
    }

    /// <summary>Выбор зала на текущий цикл: чистая функция HallSelector по слабейшей грани
    /// (SPEC_02 §3.2). Обновляет State.currentHall и State.hallHistory, затем рассылает HallSelected.</summary>
    void SelectHall()
    {
        GameConfig cfg = ResolveGameConfig();

        Hall selected = HallSelector.Select(State, cfg, _rng);
        _forcedHallIsPlaceholder = false; // автовыбор всегда даёт зал из enabledHalls

        Debug.Log("Цикл " + State.cycleIndex + ": открыт зал — " + selected + " (слабая грань)");

        if (HallSelected != null)
            HallSelected.Invoke(State.currentHall);
    }

    /// <summary>Безопасная передача GameConfig: привязанный ассет, иначе временный конфиг со значениями
    /// по умолчанию (без подмены привязанного ассета) — SPEC_02, CARD-006.</summary>
    GameConfig ResolveGameConfig()
    {
        if (gameConfig != null)
            return gameConfig;

        // Fallback: временный конфиг, чтобы игра работала и без привязанного ассета в билде.
        if (_fallbackConfig == null)
        {
            _fallbackConfig = ScriptableObject.CreateInstance<GameConfig>();
            _fallbackConfig.EnsureEnabledHalls();
            _fallbackConfig.EnsureTribunalConfig();
            Debug.LogWarning("CycleManager: gameConfig не привязан — используется временный конфиг по умолчанию.");
        }
        return _fallbackConfig;
    }

    /// <summary>Трата очка свободного времени в коридоре R1.</summary>
    public bool UseFreeTimeAction()
    {
        if (State.freeTimePoints > 0)
        {
            State.freeTimePoints--;
            State.freeTimePoints = Mathf.Max(0, State.freeTimePoints);

            if (State.freeTimePoints == 1)
            {
                string msg = "ИИ: Фиксируется нецелевой расход ресурса бодрствования. Следуйте по маршруту.";
                Debug.Log(msg);
                ShowScreenMessage(msg, 6f);
            }
            else if (State.freeTimePoints == 0)
            {
                TransitionAlarm(AlarmState.PendingAfterDialog, "потрачено последнее очко (UseFreeTimeAction)");
                Debug.Log("CycleManager: последнее очко потрачено. Зачистка ожидает закрытия диалога.");
            }
            return true;
        }

        return false;
    }

    // ── Состояние NPC (SPEC_03 §3, §6, §7; SPEC_01 §7 п. 2) ──────────────────

    /// <summary>Гарантирует существование записи State.npc[id], синхронизируя appearFromCycle из GameConfig.</summary>
    NpcState EnsureNpc(NpcId id)
    {
        if (!State.npc.TryGetValue(id, out NpcState state) || state == null)
        {
            int appear = 1;
            GameConfig cfg = ResolveGameConfig();
            if (cfg != null)
                appear = cfg.GetNpcConfig(id).appearFromCycle;

            state = new NpcState(id, appear);
            State.npc[id] = state;
        }
        return state;
    }

    /// <summary>Инициализация записей всех NPC по таблице GameConfig (вызывается при старте забега).</summary>
    public void SyncNpcStatesFromConfig()
    {
        GameConfig cfg = ResolveGameConfig();
        if (cfg == null)
            return;

        foreach (NpcId id in (NpcId[])System.Enum.GetValues(typeof(NpcId)))
        {
            NpcState existing = EnsureNpc(id);

            // appearFromCycle — из конфига (может быть перенастроен в ассете).
            existing.appearFromCycle = cfg.GetNpcConfig(id).appearFromCycle;
        }
    }

    /// <summary>Настройка NPC из GameConfig (appearFromCycle + requiredStage).</summary>
    public GameConfig.NpcConfigEntry GetNpcConfig(NpcId id)
    {
        GameConfig cfg = ResolveGameConfig();
        return cfg != null ? cfg.GetNpcConfig(id) : new GameConfig.NpcConfigEntry(id, 1, 2);
    }

    /// <summary>Текущая стадия диалога NPC (только чтение; запись — через SetNpcDialogueStage).</summary>
    public int GetNpcDialogueStage(NpcId id) => EnsureNpc(id).dialogueStage;

    /// <summary>Установка стадии диалога NPC (SPEC_01 §7 п. 2: только через методы CycleManager).</summary>
    public void SetNpcDialogueStage(NpcId id, int stage) => EnsureNpc(id).dialogueStage = stage;

    /// <summary>Текущий статус NPC.</summary>
    public NpcStatus GetNpcStatus(NpcId id) => EnsureNpc(id).status;

    /// <summary>Установка статуса NPC (Condemned — исчезает из R1).</summary>
    public void CondemnNpc(NpcId id)
    {
        NpcState state = EnsureNpc(id);
        if (state.status == NpcStatus.Condemned)
            return;
        state.status = NpcStatus.Condemned;
        NpcStatusChanged?.Invoke(id, state.status);
    }

    void ResetNpcStatesForNewRun()
    {
        foreach (NpcId id in (NpcId[])Enum.GetValues(typeof(NpcId)))
            EnsureNpc(id);

        TribunalLogic.ResetForNewRun(State.npc);
        foreach (NpcId id in (NpcId[])Enum.GetValues(typeof(NpcId)))
        {
            NpcState state = EnsureNpc(id);
            NpcStatusChanged?.Invoke(id, state.status);
        }
    }

    public void CondemnNpcs(IEnumerable<NpcId> ids)
    {
        if (ids == null)
            return;
        foreach (NpcId id in ids)
            CondemnNpc(id);
    }

    /// <summary>Таймаут Трибунала: испытание засчитано, но игрок не получает стат-награду.</summary>
    public void CompleteTribunalTimeout()
    {
        if (State.trialCompletedThisCycle)
            return;
        _trialActive = false;
        State.trialCompletedThisCycle = true;
        StopPurgeTimer();
        State.freeTimePoints = gameConfig != null ? gameConfig.freeTimePointsPerPhase : 2;
        ShowScreenMessage("Время Трибунала истекло. Вернитесь в R0.", 6f);
    }

    public void SetNpcStatus(NpcId id, NpcStatus status)
    {
        if (status == NpcStatus.Condemned)
        {
            CondemnNpc(id);
            return;
        }

        NpcState state = EnsureNpc(id);
        if (state.status == status)
            return;
        state.status = status;
        NpcStatusChanged?.Invoke(id, state.status);
    }

    /// <summary>Доступен ли NPC сейчас: появился по циклу и не осуждён (SPEC_03 §6, §7).
    /// Condemned важнее appearFromCycle: осуждённый до появления не появится вообще.</summary>
    public bool IsNpcAvailable(NpcId id)
    {
        NpcState state = EnsureNpc(id);
        if (state.status == NpcStatus.Condemned)
            return false;
        return State.cycleIndex >= state.appearFromCycle;
    }

    /// <summary>Осуждён ли NPC.</summary>
    public bool IsNpcCondemned(NpcId id) => EnsureNpc(id).status == NpcStatus.Condemned;

    /// <summary>Готов ли NPC к побегу (SPEC_03 §4): стадия >= requiredStage из GameConfig и не осуждён.</summary>
    public bool IsNpcReadyToEscape(NpcId id)
    {
        NpcState state = EnsureNpc(id);
        int requiredStage = GetNpcConfig(id).requiredStage;
        return state.IsReadyToEscape(requiredStage);
    }

    /// <summary>Порог готовности NPC из GameConfig (для dev-оверлея, SPEC_03 §8 п. 2).</summary>
    public int GetNpcRequiredStage(NpcId id) => GetNpcConfig(id).requiredStage;

    // ── Конечный автомат тревоги (SPEC_01.md §5, §9 п. 4) ────────────────────

    /// <summary>
    /// Единый метод смены состояния тревоги. Каждый переход логируется в консоль:
    /// прежнее состояние → новое, событие/причина, значение remaining (SPEC_01.md §9 п. 4).
    /// </summary>
    void TransitionAlarm(AlarmState newState, string reason)
    {
        if (State.alarm.state == newState)
            return; // переход в то же состояние не логируется

        AlarmState oldState = State.alarm.state;
        State.alarm.state = newState;

        // Побочные эффекты по таблице SPEC_01.md §5
        switch (newState)
        {
            case AlarmState.PendingAfterDialog:
                // сирены нет, таймер не запускается
                State.alarm.remaining = -1f;
                break;

            case AlarmState.Active:
                // красный свет; таймер alarmDurationSeconds из GameConfig задаётся вызывающим кодом
                SetAlarmLighting(true);
                break;

            case AlarmState.Idle:
                State.alarm.remaining = -1f;
                SetAlarmLighting(false);
                break;
        }

        Debug.Log("[AlarmFSM] " + oldState + " -> " + newState +
                  " | причина: " + reason +
                  " | remaining: " + State.alarm.remaining.ToString("0.0") + " с");
    }

    /// <summary>Включает сирену после закрытия последнего диалога, если зачистка ожидает запуска.</summary>
    public void TriggerPendingPurgeIfReady()
    {
        if (State.alarm.state != AlarmState.PendingAfterDialog)
            return;

        ShowScreenMessage("ИИ: Нарушение режима. Начинается зачистка коридора!", 5f);
        StartAlarm(gameConfig != null ? gameConfig.alarmDurationSeconds : alarmDuration);
    }

    public void StartAlarm(float duration = 30f)
    {
        State.alarm.remaining = duration;
        TransitionAlarm(AlarmState.Active, "StartAlarm (диалог закрыт после исчерпания очков)");
    }

    /// <summary>Остановка таймера зачистки.</summary>
    public void StopPurgeTimer()
    {
        TransitionAlarm(AlarmState.Idle, "StopPurgeTimer (вход в зал / испытание / цикл / сброс)");
    }

    // Для обратной совместимости
    public void StopAlarm() => StopPurgeTimer();

    void SetAlarmLighting(bool alarm)
    {
        if (r1Light != null)
        {
            r1Light.color = alarm ? alarmLightColor : normalLightColor;
        }
    }

    void ResetFreeTime()
    {
        State.freeTimePoints = gameConfig != null ? gameConfig.freeTimePointsPerPhase : 2;
        StopPurgeTimer();
    }

    /// <summary>Завершение испытания в зале с прокачкой конкретного стата.</summary>
    public void CompleteHallTrial(Stat statToGrow, string customSuccessMsg = null)
    {
        if (State.trialCompletedThisCycle)
            return;

        _trialActive = false; // CARD-009: фаза Trial завершается → EveningFree (UpdateDayPhase)
        State.trialCompletedThisCycle = true;
        StopPurgeTimer();
        State.freeTimePoints = gameConfig != null ? gameConfig.freeTimePointsPerPhase : 2;

        // CARD-010: дверь НЕ запирается здесь — игрок должен свободно выйти из зала.
        // Запирание произойдёт в NotifyCompletedHallExited() при выходе в коридор R2.

        State.stats.Grow(statToGrow);
        Debug.Log("Испытание пройдено. Вырос стат: " + PlayerStats.DisplayName(statToGrow) + ". Вернитесь в R0 для сна.");

        string msg = !string.IsNullOrEmpty(customSuccessMsg)
            ? customSuccessMsg + "\n(Вырос стат: " + PlayerStats.DisplayName(statToGrow) + "). Вернитесь в капсулу R0 для сна."
            : "Испытание пройдено! Вырос стат: " + PlayerStats.DisplayName(statToGrow) + ".\nВернитесь в капсулу R0 для сна.";

        ShowScreenMessage(msg, 6f);
    }

    /// <summary>Завершение испытания зала по умолчанию (для обратной совместимости).</summary>
    [ContextMenu("Завершить испытание зала")]
    public void CompleteHallTrial()
    {
        Face face = FaceOfHall(State.currentHall);
        Stat[] options = PlayerStats.StatsFor(face);
        Stat grown = options[UnityEngine.Random.Range(0, options.Length)];
        CompleteHallTrial(grown);
    }

    /// <summary>Переход к следующему дню/циклу (когда игрок ложится в капсулу в R0).</summary>
    [ContextMenu("Завершить цикл и перейти ко сну")]
    public void AdvanceToNextCycle()
    {
        _trialActive = false;
        State.trialCompletedThisCycle = false;
        ResetFreeTime();
        CloseAllDoors();

        State.cycleIndex++;
        Debug.Log("=== Наступил Цикл " + State.cycleIndex + " ===");

        if (State.cycleIndex > maxCycles)
            Debug.Log("Достигнут максимум циклов. Здесь должна открыться последняя возможность побега.");

        SelectHall();

        if (CycleStarted != null)
            CycleStarted.Invoke(State.cycleIndex);

        ShowScreenMessage("Вы погрузились в криосон. Наступил Цикл " + State.cycleIndex + ".", 5f);
    }

    /// <summary>Ликвидация подопытного: телепортация в R0, сброс дверей и рестарт Цикла 1 с новым подопытным.</summary>
    [ContextMenu("Завершить цикл: провал (смерть)")]
    public void CompleteCycleFail()
    {
        CompleteCycleFail("Подопытный ликвидирован патрулём.");
    }

    /// <summary>Провал испытания: текущий забег заканчивается, тело и прогресс NPC сбрасываются.</summary>
    public void FailTrial(string reason)
    {
        CompleteCycleFail(reason);
    }

    void CompleteCycleFail(string reason)
    {
        Debug.Log("Подопытный №" + _subjectNumber + " ликвидирован. Телепортация в R0...");

        StopPurgeTimer();
        CloseAllDoors();
        TeleportPlayerToSpawn();
        State.trialCompletedThisCycle = false;
        _trialActive = false;

        _failNotice = reason + "\nПробуждение следующего подопытного (Цикл 1)...";
        _failNoticeTimer = 4f;

        StartNewRun();
    }

    static Face FaceOfHall(Hall h)
    {
        switch (h)
        {
            case Hall.Press:        return Face.Physical;
            case Hall.Labyrinth:    return Face.Adaptability;
            case Hall.Amphitheater: return Face.Social;
            default:                return Face.Moral;
        }
    }

    /// <summary>Показывает сообщение ИИ в верхней центральной области экрана.</summary>
    public void ShowScreenMessage(string text, float duration = 6f)
    {
        _currentMessage = text;
        _messageTimer = duration;
    }

    /// <summary>Компактный dev-оверлей со списком всех NPC (SPEC_03 §8 п. 2).
    /// Показывается только в dev-режиме; не перекрывает подсказку F5–F8.</summary>
    void DrawNpcDevOverlay(float topY)
    {
        if (_npcOverlayStyle == null)
        {
            _npcOverlayStyle = new GUIStyle(GUI.skin.label);
            _npcOverlayStyle.fontSize = 12;
            _npcOverlayStyle.normal.textColor = new Color(0.75f, 0.9f, 1f);
        }

        string text = "[DEV] NPC:\n";
        foreach (NpcId id in (NpcId[])Enum.GetValues(typeof(NpcId)))
        {
            NpcState state = EnsureNpc(id);
            int required = GetNpcRequiredStage(id);
            bool available = IsNpcAvailable(id);
            bool ready = IsNpcReadyToEscape(id);

            text += "  " + id
                 + " | " + state.status
                 + " | " + state.dialogueStage + "/" + required
                 + " | " + (available ? "виден" : "скрыт")
                 + " | " + (ready ? "READY" : "-")
                 + "\n";
        }

        GUI.Label(new Rect(10f, topY, 620f, 20f * 6f), text, _npcOverlayStyle);
    }

    void OnGUI()
    {
        // ── 1. Отладочный HUD ──────────────────────────────────────────
        if (showDebugHud)
        {
            string hudText = "Цикл " + State.cycleIndex + "/" + maxCycles + "   Зал: " + State.currentHall;
            hudText += "   [Своб. время: " + State.freeTimePoints + "/2]";
            if (State.trialCompletedThisCycle)
                hudText += " [ЗАЛ ПРОЙДЕН — ложитесь спать в R0]";
            hudText += "\n";

            foreach (Stat s in Enum.GetValues(typeof(Stat)))
                hudText += State.stats.Describe(s) + "  (" + State.stats.Get(s) + ")\n";

            GUI.Label(new Rect(10f, 10f, 520f, 170f), hudText);
        }

        // ── 1b. DEV-панель: подсказка F5–F8 и метка зала-заглушки ──────
        // Отображается в dev-режиме независимо от showDebugHud (SPEC_02 §4.2–4.3).
        if (IsDevMode())
        {
            if (_devHudStyle == null)
            {
                _devHudStyle = new GUIStyle(GUI.skin.label);
                _devHudStyle.fontSize = 14;
                _devHudStyle.fontStyle = FontStyle.Bold;
                _devHudStyle.normal.textColor = new Color(1f, 0.85f, 0.35f);
            }

            string devText = "F5 Пресс · F6 Трибунал · F7 Амфитеатр · F8 Лабиринт";
            if (_forcedHallIsPlaceholder)
                devText = "[DEV: зал-заглушка] " + devText;

            GUI.Label(new Rect(10f, showDebugHud ? 185f : 10f, 620f, 24f), devText, _devHudStyle);

            // ── 1c. Dev-оверлей NPC (SPEC_03 §8 п. 2) ───────────────────
            // Список всех 5 NPC: id, status, dialogueStage/requiredStage, доступность, readyToEscape.
            DrawNpcDevOverlay(showDebugHud ? 213f : 38f);
        }

        // ── 2. Тревожный таймер зачистки (по центру сверху) ─────────────
        if (State.alarm.state == AlarmState.Active && State.alarm.remaining >= 0f)
        {
            if (_alarmStyle == null)
            {
                _alarmStyle = new GUIStyle(GUI.skin.label);
                _alarmStyle.alignment = TextAnchor.MiddleCenter;
                _alarmStyle.fontSize = 22;
                _alarmStyle.fontStyle = FontStyle.Bold;
                _alarmStyle.normal.textColor = new Color(1f, 0.25f, 0.25f);
            }

            string alarmText = string.Format("ВНИМАНИЕ: ЗАЧИСТКА КОРИДОРА ЧЕРЕЗ: {0:00.0} с", Mathf.Max(0f, State.alarm.remaining));
            float w = 550f;
            float h = 45f;
            float x = (Screen.width - w) / 2f;
            float y = 20f;

            GUI.Box(new Rect(x - 10f, y - 5f, w + 20f, h + 10f), GUIContent.none);
            GUI.Label(new Rect(x, y, w, h), alarmText, _alarmStyle);
        }

        // ── 3. Крупная плашка ликвидации патрулём (по центру экрана) ─────
        if (!string.IsNullOrEmpty(_failNotice) && _failNoticeTimer > 0f)
        {
            if (_failNoticeStyle == null)
            {
                _failNoticeStyle = new GUIStyle(GUI.skin.label);
                _failNoticeStyle.alignment = TextAnchor.MiddleCenter;
                _failNoticeStyle.fontSize = 22;
                _failNoticeStyle.fontStyle = FontStyle.Bold;
                _failNoticeStyle.wordWrap = true;
                _failNoticeStyle.normal.textColor = new Color(1f, 0.3f, 0.3f);
            }

            float nw = 680f;
            float nh = 100f;
            float nx = (Screen.width - nw) / 2f;
            float ny = (Screen.height - nh) / 2f;

            GUI.Box(new Rect(nx - 15f, ny - 10f, nw + 30f, nh + 20f), GUIContent.none);
            GUI.Label(new Rect(nx, ny, nw, nh), _failNotice, _failNoticeStyle);
        }

        // ── 4. Сообщения ИИ (сверху по центру, не поверх диалогов NPC) ────
        if (!string.IsNullOrEmpty(_currentMessage) && _messageTimer > 0f)
        {
            if (_subtitleStyle == null)
            {
                _subtitleStyle = new GUIStyle(GUI.skin.label);
                _subtitleStyle.alignment = TextAnchor.MiddleCenter;
                _subtitleStyle.fontSize = 18;
                _subtitleStyle.wordWrap = true;
                _subtitleStyle.normal.textColor = Color.white;
            }

            float boxW = Mathf.Min(850f, Screen.width - 40f);
            float boxH = 90f;
            float boxX = (Screen.width - boxW) / 2f;
            float boxY = State.alarm.state == AlarmState.Active ? 85f : 70f;

            GUI.Box(new Rect(boxX, boxY, boxW, boxH), GUIContent.none);
            GUI.Label(new Rect(boxX + 15f, boxY + 10f, boxW - 30f, boxH - 20f), _currentMessage, _subtitleStyle);
        }
    }
}
