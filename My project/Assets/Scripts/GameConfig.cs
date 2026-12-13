using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Конфигурация глобальных параметров игры (GameConfig).
/// Единственный источник чисел цикла дня, тревоги и дистанции автозакрытия диалога.
/// </summary>
[CreateAssetMenu(fileName = "GameConfig", menuName = "Gryozoid/GameConfig")]
public class GameConfig : ScriptableObject
{
    [Header("Цикл дня")]
    [Tooltip("Очки свободного времени в каждой фазе (утро/вечер)")]
    public int freeTimePointsPerPhase = 2;

    [Header("Тревога")]
    [Tooltip("Длительность тревоги в секундах")]
    public float alarmDurationSeconds = 30f;

    [Header("NPC диалог")]
    [Tooltip("Дистанция в метрах, при превышении которой открытый диалог автоматически закрывается")]
    public float dialogueAutoCloseDistance = 4.5f;

    [Header("Ротация залов")]
    [Tooltip("Запрет выбирать один и тот же зал больше N раз подряд (максимум N повторов перед сменой)")]
    public int maxSameHallInRow = 2;

    [Header("Доступные залы")]
    [Tooltip("Залы, среди которых ИИ выбирает испытание. Грань выключенного зала игнорируется. " +
             "Амфитеатр и Лабиринт исключены, пока не спроектированы (SPEC_02 §3.1).")]
    public List<Hall> enabledHalls = new List<Hall> { Hall.Press, Hall.Tribunal };

    [Header("NPC: циклы появления и пороги готовности")]
    [Tooltip("Настройки каждого NPC по NpcId (SPEC_03 §3–§4).")]
    public List<NpcConfigEntry> npcConfig = DefaultNpcConfig();

    [Header("Трибунал")]
    [Tooltip("Цикл, начиная с которого Трибунал выбирает реальных NPC.")]
    public int trialRealSubjectsFromCycle = 3;
    [Tooltip("NPC, которые могут попасть в пару подсудимых.")]
    public List<NpcId> tribunalEligible = DefaultTribunalEligible();

    /// <summary>Строка таблицы NPC: когда появляется и какая стадия диалога = готовность к побегу.</summary>
    [System.Serializable]
    public class NpcConfigEntry
    {
        public NpcId id;
        [Tooltip("Цикл, с которого NPC появляется в R1")] public int appearFromCycle = 1;
        [Tooltip("Стадия диалога, при которой NPC считается готовым к побегу (SPEC_03 §4)")] public int requiredStage = 2;

        public NpcConfigEntry() { }

        public NpcConfigEntry(NpcId id, int appearFromCycle, int requiredStage = 2)
        {
            this.id = id;
            this.appearFromCycle = appearFromCycle;
            this.requiredStage = requiredStage;
        }
    }

    /// <summary>Значения по умолчанию из SPEC_03 §3: Артём 1, Руслан 1, Илья 2, Савелий 2, Макс 3.</summary>
    public static List<NpcConfigEntry> DefaultNpcConfig()
    {
        return new List<NpcConfigEntry>
        {
            new NpcConfigEntry(NpcId.Artem,   1, 2),
            new NpcConfigEntry(NpcId.Ruslan,  1, 2),
            new NpcConfigEntry(NpcId.Ilya,    2, 2),
            new NpcConfigEntry(NpcId.Savely,  2, 2),
            new NpcConfigEntry(NpcId.Max,     3, 2)
        };
    }

    public static List<NpcId> DefaultTribunalEligible()
    {
        return new List<NpcId> { NpcId.Artem, NpcId.Ruslan, NpcId.Ilya, NpcId.Savely, NpcId.Max };
    }

    /// <summary>Строка настроек NPC; при отсутствии — дефолтная.</summary>
    public NpcConfigEntry GetNpcConfig(NpcId id)
    {
        EnsureNpcConfig();
        foreach (NpcConfigEntry entry in npcConfig)
            if (entry.id == id)
                return entry;

        var fallback = new NpcConfigEntry(id, 1, 2);
        npcConfig.Add(fallback);
        return fallback;
    }

    /// <summary>Значение по умолчанию для enabledHalls (SPEC_02 §3.1).</summary>
    public static List<Hall> DefaultHalls()
    {
        return new List<Hall> { Hall.Press, Hall.Tribunal };
    }

    void OnEnable()
    {
        EnsureEnabledHalls();
        EnsureNpcConfig();
        EnsureTribunalConfig();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        EnsureEnabledHalls();
        EnsureNpcConfig();
        EnsureTribunalConfig();
    }
#endif

    /// <summary>Страховка: пустой список или отсутствующие записи NPC → дефолты (старый ассет без таблицы).</summary>
    public void EnsureNpcConfig()
    {
        if (npcConfig == null || npcConfig.Count == 0)
        {
            npcConfig = DefaultNpcConfig();
            return;
        }

        // Дополняем отсутствующие NpcId значениями по умолчанию.
        List<NpcConfigEntry> defaults = DefaultNpcConfig();
        foreach (NpcConfigEntry def in defaults)
        {
            bool present = false;
            foreach (NpcConfigEntry entry in npcConfig)
            {
                if (entry != null && entry.id == def.id)
                {
                    present = true;
                    break;
                }
            }
            if (!present)
                npcConfig.Add(new NpcConfigEntry(def.id, def.appearFromCycle, def.requiredStage));
        }
    }

    /// <summary>Страховка: пустой/неинициализированный список после десериализации старого ассета → значения по умолчанию.</summary>
    public void EnsureEnabledHalls()
    {
        if (enabledHalls == null || enabledHalls.Count == 0)
            enabledHalls = DefaultHalls();
    }

    public void EnsureTribunalConfig()
    {
        if (trialRealSubjectsFromCycle < 1)
            trialRealSubjectsFromCycle = 3;
        if (tribunalEligible == null)
            tribunalEligible = DefaultTribunalEligible();
    }
}


