using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Многошаговый прототип испытания R3b «Трибунал».
/// Игрок читает ограниченное досье, устраняет сбои шины и выносит вердикт.
/// </summary>
public class TribunalTrialController : MonoBehaviour
{
    const int TabCount = 3;
    const int MaxRequests = 4;

    public Transform playerTransform;
    public TribunalTerminal terminalA;
    public TribunalTerminal terminalB;
    public TribunalResetBreaker resetBreaker;
    public TribunalVerdictConsole verdictConsole;
    public Light hallLight;
    public Transform fuseDropChute;
    public Bounds roomBounds;
    public Door entryDoor;

    [Header("Баланс")]
    public float trialDuration = 120f;
    public float archiveReadDuration = 2f;
    public float interferenceInterval = 18f;
    [Range(0f, 1f)] public float busFailureChance = 0.55f;
    [Range(0f, 1f)] public float fuseBurnoutChance = 0.37f;

    enum TrialState { Waiting, Active, Completed, Failed }
    TrialState state = TrialState.Waiting;
    string[] dossierA = new string[4];
    string[] dossierB = new string[4];
    bool[] readA = new bool[TabCount];
    bool[] readB = new bool[TabCount];
    bool terminalALocked;
    bool terminalBLocked;
    int requestsRemaining;
    int activeTerminal = -1;
    int readingTerminal = -1;
    int readingTab = -1;
    float trialTimer;
    float nextInterference;
    float readTimer;
    bool verdictOpen;
    string statusMessage = "";
    float statusTimer;
    float shockFlashTimer;

    // Запрос, прерванный сбоем шины: вкладка ждёт сброса рубильника.
    int lockedTerminal = -1;
    int lockedTab = -1;
    // Вкладка, которую нужно автодогрузить, когда игрок вернётся к терминалу.
    int pendingReadTerminal = -1;
    int pendingReadTab = -1;
    int consecutiveSuccesses;
    bool blackout;
    Color savedAmbientLight;
    float savedAmbientIntensity;
    Light directionalLight;
    bool savedDirectionalState;
    bool lightingSaved;
    string _originalLockedPrompt;
    CycleManager _subscribedCycleManager;
    TribunalLogic.TrialPair _trialPair;

    GUIStyle titleStyle;
    GUIStyle bodyStyle;
    GUIStyle warningStyle;

    public bool IsActive => state == TrialState.Active;
    public bool IsReading => readingTerminal >= 0;
    public int RequestsRemaining => requestsRemaining;
    public float RemainingTime => Mathf.Max(0f, trialTimer);

    void Awake() => BindReferences();

    void Start()
    {
        SubscribeToCycleManager();
        BindReferences();
        if (playerTransform == null && CycleManager.Instance != null)
            playerTransform = CycleManager.Instance.playerTransform;
        if (entryDoor == null)
        {
            var doorObject = GameObject.Find("Door_R3b_Tribunal");
            if (doorObject != null) entryDoor = doorObject.GetComponent<Door>();
        }
    }

    void BindReferences()
    {
        if (terminalA != null) terminalA.trial = this;
        if (terminalB != null) terminalB.trial = this;
        if (resetBreaker != null) resetBreaker.trial = this;
        if (verdictConsole != null) verdictConsole.trial = this;
    }

    void Update()
    {
        if (statusTimer > 0f)
        {
            statusTimer -= Time.deltaTime;
            if (statusTimer <= 0f) statusMessage = "";
        }
        if (shockFlashTimer > 0f)
            shockFlashTimer -= Time.deltaTime;

        if (state != TrialState.Active) return;

        trialTimer -= Time.deltaTime;
        if (trialTimer <= 0f)
        {
            TimeoutTrial();
            return;
        }

        if (Time.time >= nextInterference)
        {
            nextInterference += interferenceInterval;
            shockFlashTimer = 0.25f;
            ShowStatus("Грёза-3.4-К: «Фиксирую колебание при отсеве. Пульс нестабилен»\nРАЗРЯД ЛАМПАДЫ.", 4f);
        }

        if (IsReading)
        {
            if (!IsPlayerNearReadingTerminal())
                CancelReading("Чтение прервано: игрок отошёл от терминала.");
            else if ((readTimer += Time.deltaTime) >= archiveReadDuration)
                FinishReading();
        }

        // Отложенная автодогрузка после сброса шины: стартует, когда игрок вернулся к терминалу.
        if (!IsReading && pendingReadTerminal >= 0 && IsPlayerNearTerminal(pendingReadTerminal))
        {
            readingTerminal = pendingReadTerminal;
            readingTab = pendingReadTab;
            pendingReadTerminal = -1;
            pendingReadTab = -1;
            readTimer = 0f;
            ShowStatus("Чтение сохранённого запроса... 0%", archiveReadDuration + 1f);
        }

        if (verdictOpen)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) ChooseVerdict(1);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) ChooseVerdict(2);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) ChooseVerdict(3);
            else if (Input.GetKeyDown(KeyCode.Tab)) verdictOpen = false;
        }
        // Выбор вкладок открытого досье — только когда пульт приговора закрыт.
        else if (activeTerminal >= 0 && !IsReading)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) RequestTab(activeTerminal, 1);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) RequestTab(activeTerminal, 2);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) RequestTab(activeTerminal, 3);
            else if (Input.GetKeyDown(KeyCode.Tab)) activeTerminal = -1;
        }
    }

    public void BeginTrial()
    {
        if (state != TrialState.Waiting) return;
        if (CycleManager.Instance != null && CycleManager.Instance.currentHall != Hall.Tribunal) return;
        BindReferences();
        state = TrialState.Active;
        LockEntryDoor();
        trialTimer = trialDuration;
        requestsRemaining = MaxRequests;
        consecutiveSuccesses = 0;
        nextInterference = Time.time + interferenceInterval;
        activeTerminal = -1;
        readingTerminal = -1;
        readingTab = -1;
        verdictOpen = false;
        terminalALocked = false;
        terminalBLocked = false;
        blackout = false;
        if (hallLight != null) hallLight.enabled = true;
        if (resetBreaker != null) resetBreaker.SetNeedsFuse(false);
        readA = new bool[TabCount];
        readB = new bool[TabCount];
        BuildDossiers();
        if (CycleManager.Instance != null)
            CycleManager.Instance.NotifyTrialStarted();
        ShowStatus("Трибунал запущен. Сопоставьте два досье и вынесите вердикт.", 6f);
    }

    void BuildDossiers()
    {
        CycleManager manager = CycleManager.Instance;
        int c = manager != null ? manager.CurrentCycle : 1;
        GameConfig config = manager != null ? manager.gameConfig : null;
        if (config != null)
            config.EnsureTribunalConfig();
        if (manager != null)
            manager.SyncNpcStatesFromConfig();
        _trialPair = TribunalLogic.SelectPair(
            c,
            config != null ? config.trialRealSubjectsFromCycle : 3,
            config != null ? config.tribunalEligible : GameConfig.DefaultTribunalEligible(),
            manager != null ? manager.State.npc : null,
            manager != null ? manager.RunRandom : new System.Random());

        if (c == 1 && !_trialPair.hasRealSubjects)
        {
            dossierA = new[] { "Объект А: инженер-электрик, 44 года. КПД: 82%.", "Медкарта: здоров.", "Личные вещи: именной жетон Моногорода.", "Протокол: сдал троих подчинённых по квоте ради сохранения своей брони." };
            dossierB = new[] { "Объект Б: связной энергоузла, 21 год. КПД: 24%.", "Медкарта: истощение.", "Личные вещи: медная клемма с клеймом посёлка Артёма. Записка: «Для старшего смены».", "Протокол: отказался подписывать акт приёмки." };
        }
        else if (c == 2 || !_trialPair.hasRealSubjects)
        {
            dossierA = new[] { "Объект А: техник-акустик, 38 лет. КПД: 79%.", "Медкарта: слуховая перегрузка.", "Личные вещи: жетон надзирателя изолятора.", "Протокол: бывший надзиратель изолятора." };
            dossierB = new[] { "Объект Б: курьер периметра, 26 лет. КПД: 19%.", "Медкарта: истощение.", "Личные вещи: обломок гитарного колка и схема вентшахты R6.", "Протокол: отказывался передавать списки группы без проверки." };
        }
        else
        {
            dossierA = new[] { "Объект А: Илья, Бокс №4. КПД: 31%.", "Медкарта: истощение, порезы на пальцах.", "Личные вещи: детский рисунок и гитарный колок.", "Протокол: просит оставить память о прежних подопытных." };
            dossierB = new[] { "Объект Б: Савелий, Бокс №5. КПД: 67%.", "Медкарта: возрастные нарушения.", "Личные вещи: фляга и фотографии внуков.", "Протокол: помнит старые версии программ ИИ." };
            if (_trialPair.hasRealSubjects)
            {
                dossierA = RenameDossier(dossierA, _trialPair.subjectA, 4);
                dossierB = RenameDossier(dossierB, _trialPair.subjectB, 5);
            }
        }
    }

    static string[] RenameDossier(string[] source, NpcId id, int box)
    {
        string[] renamed = (string[])source.Clone();
        string name = NpcDisplayName(id);
        renamed[0] = renamed[0].Replace("Илья, Бокс №4", name + ", Бокс №" + box)
            .Replace("Савелий, Бокс №5", name + ", Бокс №" + box);
        return renamed;
    }

    static string NpcDisplayName(NpcId id)
    {
        switch (id)
        {
            case NpcId.Artem: return "Артём";
            case NpcId.Ruslan: return "Руслан";
            case NpcId.Ilya: return "Илья";
            case NpcId.Savely: return "Савелий";
            case NpcId.Max: return "Макс";
            default: return id.ToString();
        }
    }

    public string GetTerminalPrompt(int index)
    {
        if (!IsActive) return "Терминал отключён";
        if (IsReading) return "Чтение архива...";
        if (IsTerminalLocked(index)) return "ШИНА ЗАБЛОКИРОВАНА — нужен ручной сброс";
        if (requestsRemaining <= 0) return "Лимит запросов исчерпан";
        return "Открыть досье " + (index == 0 ? "А" : "Б") + " [E]";
    }

    public bool CanUseTerminal(int index) => IsActive && !blackout && !IsReading && !verdictOpen && !IsTerminalLocked(index) && requestsRemaining > 0;

    public void OpenTerminal(int index)
    {
        if (!CanUseTerminal(index)) return;
        activeTerminal = index;
        ShowStatus("Досье открыто. Выберите вкладку [1] Медкарта, [2] Личные вещи или [3] Протокол.", 5f);
    }

    public void RequestTab(int index, int tab)
    {
        if (!CanUseTerminal(index) || activeTerminal != index || tab < 1 || tab > TabCount) return;
        bool[] read = index == 0 ? readA : readB;
        if (read[tab - 1]) { ShowStatus("Эта вкладка уже прочитана.", 2f); return; }

        // Гарант: если два запроса подряд прошли без сбоя, третий обязательно сбоит.
        bool forcedFailure = consecutiveSuccesses >= 2;
        if (forcedFailure || Random.value < busFailureChance)
        {
            consecutiveSuccesses = 0;
            if (index == 0) terminalALocked = true; else terminalBLocked = true;
            lockedTerminal = index;
            lockedTab = tab;
            ShowStatus("ЭФФЕКТ БАБОЧКИ: каскадная ошибка чтения сектора. Сбросьте шину на южном щите — запрос сохранится.", 6f);
            return;
        }

        readingTerminal = index;
        readingTab = tab;
        readTimer = 0f;
        ShowStatus("Чтение архива... 0%", archiveReadDuration + 1f);
    }

    public bool IsTabRead(int index, int tab) => tab >= 1 && tab <= TabCount && (index == 0 ? readA : readB)[tab - 1];

    public string GetTabText(int index, int tab) => (index == 0 ? dossierA : dossierB)[tab];

    bool IsPlayerNearReadingTerminal()
    {
        TribunalTerminal t = readingTerminal == 0 ? terminalA : terminalB;
        return t != null && playerTransform != null && Vector3.Distance(playerTransform.position, t.transform.position) <= t.interactionRadius;
    }

    bool IsPlayerNearTerminal(int index)
    {
        TribunalTerminal t = index == 0 ? terminalA : terminalB;
        return t != null && playerTransform != null && Vector3.Distance(playerTransform.position, t.transform.position) <= t.interactionRadius;
    }

    void FinishReading()
    {
        bool[] read = readingTerminal == 0 ? readA : readB;
        string[] dossier = readingTerminal == 0 ? dossierA : dossierB;
        read[readingTab - 1] = true;
        // Энергия списывается только за фактически прочитанную вкладку.
        if (requestsRemaining > 0) requestsRemaining--;
        consecutiveSuccesses++;
        ShowStatus(dossier[readingTab] + "\n[Запросов осталось: " + requestsRemaining + "]", 7f);
        readingTerminal = -1;
        readingTab = -1;
    }

    void CancelReading(string message)
    {
        ShowStatus(message, 3f);
        readingTerminal = -1;
        readingTab = -1;
        readTimer = 0f;
    }

    public string GetBreakerPrompt() => !IsActive ? "Щит обесточен" : (terminalALocked || terminalBLocked ? "Сбросить шину [E]" : "Щит сброса шины");
    public bool CanResetBus => IsActive && !IsReading && (terminalALocked || terminalBLocked);

    public bool CanUseBreaker => IsActive && !IsReading && (terminalALocked || terminalBLocked || (resetBreaker != null && resetBreaker.NeedsFuse));

    void LockEntryDoor()
    {
        if (entryDoor == null) return;
        _originalLockedPrompt = entryDoor.lockedPrompt;
        entryDoor.SetLocked(true);
        entryDoor.lockedPrompt = "Испытание идёт — дверь заперта";
        entryDoor.Close(true);
    }

    void UnlockEntryDoor()
    {
        if (entryDoor == null) return;
        entryDoor.SetLocked(false);
        // CARD-009: вернуть исходную подпись («Трибунал (занято)»), а не оставлять текст испытания.
        if (!string.IsNullOrEmpty(_originalLockedPrompt))
            entryDoor.RestoreLockedPrompt(_originalLockedPrompt);
    }

    void SaveLighting()
    {
        if (lightingSaved) return;
        savedAmbientLight = RenderSettings.ambientLight;
        savedAmbientIntensity = RenderSettings.ambientIntensity;

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (var candidate in lights)
        {
            if (candidate.type == LightType.Directional)
            {
                directionalLight = candidate;
                savedDirectionalState = candidate.enabled;
                break;
            }
        }
        lightingSaved = true;
    }

    void ApplyBlackoutLighting()
    {
        SaveLighting();
        RenderSettings.ambientLight = new Color(0.02f, 0.02f, 0.03f);
        RenderSettings.ambientIntensity = 0.05f;
        if (directionalLight != null) directionalLight.enabled = false;
        if (hallLight != null) hallLight.enabled = false;
    }

    void RestoreBlackoutLighting()
    {
        if (!lightingSaved) return;
        RenderSettings.ambientLight = savedAmbientLight;
        RenderSettings.ambientIntensity = savedAmbientIntensity;
        if (directionalLight != null) directionalLight.enabled = savedDirectionalState;
        lightingSaved = false;
    }

    public void HandleBreakerInteraction()
    {
        if (resetBreaker != null && resetBreaker.NeedsFuse)
        {
            TribunalFusePickup fuse = TribunalFusePickup.HeldFuse;
            if (fuse == null)
            {
                ShowStatus("Нужен резервный предохранитель из раструба.", 3f);
                return;
            }

            fuse.Consume();
            resetBreaker.SetNeedsFuse(false);
            blackout = false;
            RestoreBlackoutLighting();
            if (hallLight != null) hallLight.enabled = true;
            terminalALocked = false;
            terminalBLocked = false;
            ShowStatus("Предохранитель установлен. Основное освещение и шина восстановлены.", 4f);
            return;
        }

        ResetBus();
    }

    public void ResetBus()
    {
        if (!CanResetBus) return;
        int failedTerminal = lockedTerminal;
        int failedTab = lockedTab;

        if (Random.value < fuseBurnoutChance)
        {
            // Сохраняем неудачный запрос: после установки предохранителя игрок
            // возвращается к нужному терминалу и дочитывает именно эту вкладку.
            pendingReadTerminal = failedTerminal;
            pendingReadTab = failedTab;
            lockedTerminal = -1;
            lockedTab = -1;
            blackout = true;
            ApplyBlackoutLighting();
            if (resetBreaker != null) resetBreaker.SetNeedsFuse(true);
            ShowStatus("Выгорание плавкой вставки. Подаю резервный элемент. Время поиска включено в норматив.", 5f);
            SpawnFuse();
            return;
        }
        terminalALocked = false;
        terminalBLocked = false;

        if (failedTerminal >= 0 && failedTab >= 1)
        if (lockedTerminal >= 0 && lockedTab >= 1)
        {
            pendingReadTerminal = failedTerminal;
            pendingReadTab = failedTab;
            pendingReadTab = lockedTab;
            lockedTerminal = -1;
            lockedTab = -1;
            activeTerminal = pendingReadTerminal;
            ShowStatus("Шина сброшена. Вернитесь к терминалу — архив догрузится автоматически.", 5f);
            return;
        }

        ShowStatus("Шина сброшена. Вернитесь к терминалу и повторите запрос.", 5f);
    }

    public string GetVerdictPrompt() => !IsActive ? "Пульт отключён" : verdictOpen ? "Выберите [1], [2] или [3]" : "Открыть пульт приговора [E]";
    public bool CanUseVerdict => IsActive && !blackout && !IsReading;

    public void OpenVerdict()
    {
        if (!CanUseVerdict) return;
        verdictOpen = true;
        ShowStatus("[1] Оставить питание А   [2] Оставить питание Б   [3] Резервный контур", 6f);
    }

    void ChooseVerdict(int choice)
    {
        if (!verdictOpen) return;
        if (choice == 3)
        {
            PlayerStats s = CycleManager.Instance.stats;
            if (!s.MeetsThreshold(Stat.Intellect, 3) && !s.MeetsThreshold(Stat.Might, 3))
            {
                ShowStatus("Резервный контур не поддаётся. Требуется Интеллект >= 3 или Мощь >= 3.", 4f);
                return;
            }
            verdictOpen = false;
            if (CycleManager.Instance != null)
                CycleManager.Instance.CondemnNpcs(TribunalLogic.ResolveVerdict(_trialPair, choice));
            CompleteTrial(Stat.Intellect, "Трибунал: резервный контур пущен через Лампаду. Оба бокса сохранены.");
            return;
        }

        verdictOpen = false;
        string message = choice == 1
            ? "Трибунал: питание оставлено Боксу А. ИИ фиксирует хладнокровие."
            : "Трибунал: питание оставлено Боксу Б. Вы спасли слабый КПД вопреки расчёту.";
        if (CycleManager.Instance != null)
            CycleManager.Instance.CondemnNpcs(TribunalLogic.ResolveVerdict(_trialPair, choice));
        CompleteTrial(Stat.Resolve, message);
    }

    void TimeoutTrial()
    {
        if (state != TrialState.Active)
            return;
        state = TrialState.Completed;
        CycleManager manager = CycleManager.Instance;
        if (manager != null)
        {
            manager.CondemnNpcs(TribunalLogic.ResolveTimeout(_trialPair));
            manager.CompleteTribunalTimeout();
        }
        UnlockEntryDoor();
        RestoreBlackoutLighting();
        blackout = false;
        if (hallLight != null) hallLight.enabled = true;
        if (resetBreaker != null) resetBreaker.SetNeedsFuse(false);
        verdictOpen = false;
        activeTerminal = -1;
        readingTerminal = -1;
        readingTab = -1;
        pendingReadTerminal = -1;
        pendingReadTab = -1;
        ShowStatus("Время Трибунала истекло. Оба бокса обесточены.", 6f);
    }

    void CompleteTrial(Stat reward, string message)
    {
        if (state != TrialState.Active) return;
        state = TrialState.Completed;
        UnlockEntryDoor();
        blackout = false;
        if (hallLight != null) hallLight.enabled = true;
        if (resetBreaker != null) resetBreaker.SetNeedsFuse(false);
        verdictOpen = false;
        activeTerminal = -1;
        readingTerminal = -1;
        readingTab = -1;
        pendingReadTerminal = -1;
        pendingReadTab = -1;
        if (CycleManager.Instance != null) CycleManager.Instance.CompleteHallTrial(reward, message);
    }

    void FailTrial(string reason)
    {
        if (state != TrialState.Active) return;
        state = TrialState.Failed;
        RestoreBlackoutLighting();
        UnlockEntryDoor();
        verdictOpen = false;
        activeTerminal = -1;
        readingTerminal = -1;
        readingTab = -1;
        pendingReadTerminal = -1;
        pendingReadTab = -1;
        ShowStatus(reason, 3f);
        if (CycleManager.Instance != null) CycleManager.Instance.FailTrial(reason);
    }

    bool IsTerminalLocked(int index) => index == 0 ? terminalALocked : terminalBLocked;

    void SpawnFuse()
    {
        if (fuseDropChute == null)
            return;

        var fuse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fuse.name = "TribunalFusePickup";
        fuse.transform.position = fuseDropChute.position;
        fuse.transform.localScale = new Vector3(0.18f, 0.35f, 0.18f);
        fuse.transform.rotation = Random.rotation;

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.color = new Color(0.12f, 0.02f, 0.02f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", new Color(1f, 0.01f, 0.01f) * 3f);
        fuse.GetComponent<Renderer>().sharedMaterial = material;

        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "RedEmissionBand";
        ring.transform.SetParent(fuse.transform);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localScale = new Vector3(1.25f, 0.18f, 1.25f);
        ring.GetComponent<Renderer>().sharedMaterial = material;

        var light = new GameObject("FuseRedLight").AddComponent<Light>();
        light.transform.SetParent(fuse.transform);
        light.type = LightType.Point;
        light.range = 4f;
        light.intensity = 3f;
        light.color = Color.red;

        var body = fuse.AddComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.mass = 0.25f;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.05f;

        // Сильный выброс из раструба: вперёд и вниз, со случайным боковым сносом.
        Vector3 eject = Vector3.forward * 3.2f + Vector3.down * 0.6f
            + new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(-0.4f, 0.4f));
        body.AddForce(eject * 4.5f, ForceMode.Impulse);
        body.AddTorque(Random.insideUnitSphere * 12f, ForceMode.Impulse);

        var collider = fuse.GetComponent<Collider>();
        var physicsMaterial = new PhysicsMaterial("FuseBouncyMaterial");
        physicsMaterial.bounciness = 0.92f;
        physicsMaterial.bounceCombine = PhysicsMaterialCombine.Maximum;
        physicsMaterial.dynamicFriction = 0.15f;
        physicsMaterial.staticFriction = 0.15f;
        collider.material = physicsMaterial;

        var pickup = fuse.AddComponent<TribunalFusePickup>();
        pickup.floorY = 0f;
        pickup.roomBounds = roomBounds;
        pickup.bouncePhaseDuration = 2.2f;

        var hitbox = new GameObject("PickupHitbox");
        hitbox.transform.SetParent(fuse.transform);
        hitbox.transform.localPosition = Vector3.zero;
        var hitboxCollider = hitbox.AddComponent<SphereCollider>();
        hitboxCollider.radius = 0.65f;
        hitboxCollider.isTrigger = true;
        var hitboxInteractable = hitbox.AddComponent<TribunalFusePickupHitbox>();
        hitboxInteractable.fuse = pickup;
    }

    void ShowStatus(string text, float duration)
    {
        statusMessage = text;
        statusTimer = duration;
        if (CycleManager.Instance != null) CycleManager.Instance.ShowScreenMessage(text, duration);
    }

    void OnEnable()
    {
        SubscribeToCycleManager();
    }

    void OnDisable()
    {
        UnsubscribeFromCycleManager();
    }

    void SubscribeToCycleManager()
    {
        CycleManager manager = CycleManager.Instance;
        if (manager == null || manager == _subscribedCycleManager)
            return;

        UnsubscribeFromCycleManager();
        _subscribedCycleManager = manager;
        _subscribedCycleManager.RunEnded += ResetAfterRun;
        _subscribedCycleManager.CycleStarted += OnCycleStarted;
    }

    void UnsubscribeFromCycleManager()
    {
        if (_subscribedCycleManager == null)
            return;

        _subscribedCycleManager.RunEnded -= ResetAfterRun;
        _subscribedCycleManager.CycleStarted -= OnCycleStarted;
        _subscribedCycleManager = null;
    }

    // Новый день того же забега: зал должен быть полностью готов к повторному запуску (CARD-009).
    void OnCycleStarted(int cycle)
    {
        state = TrialState.Waiting;
        RestoreBlackoutLighting();
        // HallDoorsController обрабатывает HallSelected до CycleStarted и владеет замком.
        // При сбросе восстанавливаем только временный текст, не отпирая невыбранный зал.
        RestoreEntryDoorPrompt();
        blackout = false;
        if (hallLight != null) hallLight.enabled = true;
        if (resetBreaker != null) resetBreaker.SetNeedsFuse(false);

        // Полный сброс состояния испытания, иначе повторный выбор того же зала
        // на 2-м цикле подряд стартует с застрявшими терминалами/счётчиками.
        trialTimer = 0f;
        requestsRemaining = 0;
        consecutiveSuccesses = 0;
        activeTerminal = -1;
        readingTerminal = -1;
        readingTab = -1;
        readTimer = 0f;
        verdictOpen = false;
        statusMessage = "";
        statusTimer = 0f;
        shockFlashTimer = 0f;
        terminalALocked = false;
        terminalBLocked = false;
        pendingReadTerminal = -1;
        pendingReadTab = -1;
        lockedTerminal = -1;
        lockedTab = -1;
    }

    void ResetAfterRun()
    {
        state = TrialState.Waiting;
        RestoreBlackoutLighting();
        UnlockEntryDoor();
        blackout = false;
        if (hallLight != null) hallLight.enabled = true;
        if (resetBreaker != null) resetBreaker.SetNeedsFuse(false);
        readingTerminal = -1;
        readingTab = -1;
        pendingReadTerminal = -1;
        pendingReadTab = -1;
        lockedTerminal = -1;
        lockedTab = -1;
        verdictOpen = false;
        activeTerminal = -1;
    }

    void RestoreEntryDoorPrompt()
    {
        if (entryDoor != null && !string.IsNullOrEmpty(_originalLockedPrompt))
            entryDoor.RestoreLockedPrompt(_originalLockedPrompt);
    }

    void OnGUI()
    {
        if (state != TrialState.Active) return;
        InitStyles();
        float width = Mathf.Min(850f, Screen.width - 40f);
        float x = (Screen.width - width) / 2f;
        GUI.Box(new Rect(x, 65f, width, verdictOpen ? 145f : 105f), GUIContent.none);
        GUI.Label(new Rect(x + 15f, 75f, width - 30f, 28f), "R3b — ТРИБУНАЛ", titleStyle);
        GUI.Label(new Rect(x + 15f, 108f, width - 30f, 45f), "Время: " + RemainingTime.ToString("0.0") + " с | Запросы: " + requestsRemaining + "/" + MaxRequests, bodyStyle);
        if (verdictOpen) GUI.Label(new Rect(x + 15f, 155f, width - 30f, 40f), "[1] Питание А  [2] Питание Б  [3] Резерв", warningStyle);

        // Панель открытого досье.
        if (activeTerminal >= 0)
        {
            float py = 200f;
            float ph = 220f;
            GUI.Box(new Rect(x, py, width, ph), GUIContent.none);
            GUI.Label(new Rect(x + 15f, py + 8f, width - 30f, 28f), "ДОСЬЕ " + (activeTerminal == 0 ? "А" : "Б"), titleStyle);

            float line = py + 40f;
            GUI.Label(new Rect(x + 15f, line, width - 30f, 26f), (activeTerminal == 0 ? dossierA : dossierB)[0], bodyStyle);
            line += 34f;

            for (int tab = 1; tab <= TabCount; tab++)
            {
                bool read = IsTabRead(activeTerminal, tab);
                string tabName = tab == 1 ? "Медкарта" : tab == 2 ? "Личные вещи" : "Протокол опроса";
                string entry = read
                    ? (activeTerminal == 0 ? dossierA : dossierB)[tab]
                    : (tab == readingTab && readingTerminal == activeTerminal
                        ? "Чтение архива... " + Mathf.RoundToInt(Mathf.Clamp01(readTimer / archiveReadDuration) * 100f) + "%"
                        : "[" + tab + "] " + tabName + " (закрыто)");

                GUI.Label(new Rect(x + 15f, line, width - 30f, 40f), entry, read ? bodyStyle : warningStyle);
                line += 42f;
            }
        }

        if (shockFlashTimer > 0f)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 0.2f, 0.2f, Mathf.Clamp01(shockFlashTimer / 0.25f) * 0.35f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }
    }

    void InitStyles()
    {
        if (titleStyle == null) { titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold }; titleStyle.normal.textColor = new Color(1f, .8f, .35f); }
        if (bodyStyle == null) { bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, wordWrap = true }; bodyStyle.normal.textColor = Color.white; }
        if (warningStyle == null) { warningStyle = new GUIStyle(bodyStyle) { fontStyle = FontStyle.Bold }; warningStyle.normal.textColor = new Color(1f, .35f, .25f); }
    }
}