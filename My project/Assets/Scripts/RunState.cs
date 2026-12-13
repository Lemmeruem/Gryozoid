using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// Фазы дня по SPEC_01.md §4.
/// </summary>
public enum DayPhase
{
    MorningFree,   // Утреннее свободное время (2 очка)
    MorningAlarm,  // Утренняя тревога (таймер 30 с)
    Trial,         // Испытание в зале (тревоги нет)
    EveningFree,   // Вечернее свободное время (2 очка)
    EveningAlarm   // Вечерняя тревога (таймер 30 с, затем E на капсулу)
}

/// <summary>
/// Состояния тревоги по SPEC_01.md §5.
/// </summary>
public enum AlarmState
{
    Idle,               // Тревоги нет
    PendingAfterDialog, // Последнее очко потрачено, ждём закрытия диалога
    Active              // Идёт отсчёт таймера (красный свет, сирена)
}

/// <summary>
/// Данные тревоги (состояние + оставшееся время).
/// Сериализуется в инспекторе для отладки.
/// </summary>
[System.Serializable]
public struct AlarmData
{
    public AlarmState state;
    public float remaining; // в секундах, может быть -1 если таймер не запущен

    public AlarmData(AlarmState s, float r)
    {
        state = s;
        remaining = r;
    }
}

/// <summary>Идентификаторы соседей по капсульному блоку (SPEC_03 §3).</summary>
public enum NpcId { Artem, Ruslan, Ilya, Savely, Max }

/// <summary>Статус NPC в забеге (SPEC_03 §3).</summary>
public enum NpcStatus
{
    InBlock,   // живёт в R1, доступен для диалога
    Condemned  // осуждён Трибуналом — исчезает из R1
}

/// <summary>
/// Состояние NPC в забеге (SPEC_03 §3).
/// Хранится в RunState.npc[NpcId]; запись — только через методы CycleManager.
/// </summary>
[System.Serializable]
public class NpcState
{
    public NpcId id = NpcId.Artem;
    public int appearFromCycle = 1;
    public NpcStatus status = NpcStatus.InBlock;
    public int dialogueStage = 0; // начальное значение совпадает со стартовым currentStage в NpcDialogue.cs

    public NpcState() { }

    public NpcState(NpcId id, int appearFromCycle, NpcStatus status = NpcStatus.InBlock, int dialogueStage = 0)
    {
        this.id = id;
        this.appearFromCycle = appearFromCycle;
        this.status = status;
        this.dialogueStage = dialogueStage;
    }

    /// <summary>Готовность к побегу (SPEC_03 §4):
    /// (dialogueStage >= requiredStage) && (status != Condemned).
    /// Порог requiredStage приходит из GameConfig — константа в коде не зашита.</summary>
    public bool IsReadyToEscape(int requiredStage)
    {
        return dialogueStage >= requiredStage && status != NpcStatus.Condemned;
    }

    /// <summary>Чистая функция вычисления без состояния — для EditMode-тестов и внешних вызовов.</summary>
    public static bool ComputeReadyToEscape(int dialogueStage, int requiredStage, NpcStatus status)
    {
        return dialogueStage >= requiredStage && status != NpcStatus.Condemned;
    }
}

/// <summary>
/// Запись истории выбранных залов (SPEC_02 §4.1).
/// forced = true — выбор сделан через dev-панель (F5–F8); для правила повторов
/// такие записи равноправны с автоматическими (forced = false).
/// </summary>
[System.Serializable]
public struct HallHistoryEntry
{
    public Hall hall;
    public bool forced;

    public HallHistoryEntry(Hall h, bool isForced = false)
    {
        hall = h;
        forced = isForced;
    }
}

/// <summary>
/// RunState — единственный источник правды о состоянии забега.
/// По SPEC_01.md §3: все поля, относящиеся к циклу дня, хранятся здесь.
/// CycleManager остаётся оркестратором (таймеры, события), но не владеет данными.
/// </summary>
[System.Serializable]
public class RunState
{
    [Header("Номер забега")]
    public int cycleIndex = 1;

    [Header("Фаза дня")]
    public DayPhase phase = DayPhase.MorningFree;

    [Header("Свободное время")]
    public int freeTimePoints = 2;

    [Header("Тревога")]
    public AlarmData alarm = new AlarmData(AlarmState.Idle, -1f);

    [Header("Испытание")]
    public bool trialCompletedThisCycle = false;
    public Hall currentHall = Hall.Press;
    public List<HallHistoryEntry> hallHistory = new List<HallHistoryEntry>();

    [Header("Статы игрока")]
    public PlayerStats stats = new PlayerStats();

    [Header("Состояние NPC")]
    // Ключ — NpcId (SPEC_03 §3); запись — только через методы CycleManager.
    public Dictionary<NpcId, NpcState> npc = new Dictionary<NpcId, NpcState>();

    // TODO: SPEC_psychotype, SPEC_escape, SPEC_news — поля добавить вместе со спеками

    // Примечание: отдельный метод Reset() удалён (CARD-004): сброс при провале выполняет
    // CycleManager.CompleteCycleFail/StartNewRun напрямую по полям — поведение прототипа сохранено.
}
