using System;
using UnityEngine;

/// <summary>
/// Пять статов игрока. Подробности — в техническом ядре пролога, §6.4.
/// </summary>
public enum Stat { Might, Speed, Intellect, Charisma, Resolve }

/// <summary>
/// Четыре «грани», по которым ИИ выбирает испытание (техядро, §2).
/// Адаптивность складывается из двух статов: Speed (рефлекс) и Intellect (анализ).
/// </summary>
public enum Face { Physical, Adaptability, Social, Moral }

/// <summary>
/// Залы испытаний (техядро, §1): R3a, R3b, R3c, R3d.
/// </summary>
public enum Hall { Press, Tribunal, Amphitheater, Labyrinth }

[Serializable]
public class PlayerStats
{
    public const int Min = 0;
    public const int Max = 10;

    [SerializeField] int[] values = new int[Enum.GetValues(typeof(Stat)).Length];

    void EnsureSize()
    {
        int n = Enum.GetValues(typeof(Stat)).Length;
        if (values == null || values.Length != n)
            Array.Resize(ref values, n);
    }

    public int Get(Stat s)
    {
        EnsureSize();
        return values[(int)s];
    }

    public void Set(Stat s, int v)
    {
        EnsureSize();
        values[(int)s] = Mathf.Clamp(v, Min, Max);
    }

    public void Grow(Stat s, int amount = 1)
    {
        Set(s, Get(s) + amount);
    }

    /// <summary>Случайный стартовый профиль: у каждого подопытного он свой.</summary>
    public void Randomize(int minValue = 1, int maxValue = 5)
    {
        foreach (Stat s in Enum.GetValues(typeof(Stat)))
            Set(s, UnityEngine.Random.Range(minValue, maxValue + 1));
    }

    // ---------- Грани и залы ----------

    public float FaceScore(Face f)
    {
        switch (f)
        {
            case Face.Physical:     return Get(Stat.Might);
            case Face.Adaptability: return (Get(Stat.Speed) + Get(Stat.Intellect)) / 2f;
            case Face.Social:       return Get(Stat.Charisma);
            default:                return Get(Stat.Resolve);
        }
    }

    /// <summary>Самая слабая грань. При равенстве выбирается случайная из слабейших.
    /// Если указан excludeHall, выбирается слабейшая грань среди не ведущих в этот зал (защита от повтора зала подряд).</summary>
    public Face WeakestFace(Hall? excludeHall = null)
    {
        Face[] all = (Face[])Enum.GetValues(typeof(Face));
        System.Collections.Generic.List<Face> candidates = new System.Collections.Generic.List<Face>();

        foreach (Face f in all)
        {
            if (!excludeHall.HasValue || HallFor(f) != excludeHall.Value)
                candidates.Add(f);
        }

        if (candidates.Count == 0)
            candidates.AddRange(all);

        float lowest = float.MaxValue;
        foreach (Face f in candidates)
            lowest = Mathf.Min(lowest, FaceScore(f));

        System.Collections.Generic.List<Face> bestCandidates = new System.Collections.Generic.List<Face>();
        foreach (Face f in candidates)
        {
            if (Mathf.Approximately(FaceScore(f), lowest))
                bestCandidates.Add(f);
        }

        return bestCandidates[UnityEngine.Random.Range(0, bestCandidates.Count)];
    }

    /// <summary>
    /// Самая слабая грань среди граней, чей зал входит в allowedHalls (SPEC_02 §3.1, §3.2 шаги 1–4).
    /// Грань выключенного зала игнорируется. Ничья разрешается через rng (детерминированно в тестах).
    /// Если allowedHalls пуст — учитываются все грани.
    /// </summary>
    public Face WeakestFace(System.Collections.Generic.ICollection<Hall> allowedHalls, System.Random rng)
    {
        System.Collections.Generic.List<Face> candidates = FacesByWeakness(allowedHalls);
        if (candidates.Count == 0)
            return Face.Physical;

        float lowest = FaceScore(candidates[0]);
        System.Collections.Generic.List<Face> tied = new System.Collections.Generic.List<Face>();
        foreach (Face f in candidates)
        {
            if (Mathf.Approximately(FaceScore(f), lowest))
                tied.Add(f);
        }

        if (rng == null)
            return tied[0];

        return tied[rng.Next(tied.Count)];
    }

    /// <summary>
    /// Грани, чей зал входит в allowedHalls, отсортированные по возрастанию счёта (слабейшая первая).
    /// Нужна для шага 5 алгоритма SPEC_02 §3.2 (зал следующей по слабости грани).
    /// При пустом allowedHalls учитываются все грани.
    /// </summary>
    public System.Collections.Generic.List<Face> FacesByWeakness(System.Collections.Generic.ICollection<Hall> allowedHalls)
    {
        Face[] all = (Face[])Enum.GetValues(typeof(Face));
        System.Collections.Generic.List<Face> list = new System.Collections.Generic.List<Face>();

        foreach (Face f in all)
        {
            if (allowedHalls == null || allowedHalls.Count == 0 || ContainsHall(allowedHalls, HallFor(f)))
                list.Add(f);
        }

        list.Sort((a, b) =>
        {
            int cmp = FaceScore(a).CompareTo(FaceScore(b));
            if (cmp != 0) return cmp;
            // Детерминированный тайбрейк при равных счётах (List.Sort нестабильна).
            return ((int)a).CompareTo((int)b);
        });
        return list;
    }

    static bool ContainsHall(System.Collections.Generic.ICollection<Hall> halls, Hall hall)
    {
        foreach (Hall h in halls)
            if (h == hall)
                return true;
        return false;
    }

    public static Hall HallFor(Face f)
    {
        switch (f)
        {
            case Face.Physical:     return Hall.Press;
            case Face.Adaptability: return Hall.Labyrinth;
            case Face.Social:       return Hall.Amphitheater;
            default:                return Hall.Tribunal;
        }
    }

    public static Stat[] StatsFor(Face f)
    {
        switch (f)
        {
            case Face.Physical:     return new[] { Stat.Might };
            case Face.Adaptability: return new[] { Stat.Speed, Stat.Intellect };
            case Face.Social:       return new[] { Stat.Charisma };
            default:                return new[] { Stat.Resolve };
        }
    }

    // ---------- Проверки (гибрид из техядра, §6.4) ----------

    /// <summary>Жёсткий порог — для редких, определяющих характер действий (например, ампутация).</summary>
    public bool MeetsThreshold(Stat s, int required)
    {
        return Get(s) >= required;
    }

    /// <summary>Вероятностная проверка — для рядовых действий (грубость, блеф и т. п.).</summary>
    public bool Roll(Stat s, int difficulty)
    {
        float chance = Mathf.Clamp01(0.5f + 0.1f * (Get(s) - difficulty));
        return UnityEngine.Random.value < chance;
    }

    // ---------- Расплывчатое описание вместо чисел ----------

    public static string DisplayName(Stat s)
    {
        switch (s)
        {
            case Stat.Might:     return "Мощь";
            case Stat.Speed:     return "Скорость";
            case Stat.Intellect: return "Интеллект";
            case Stat.Charisma:  return "Харизма";
            default:             return "Решительность";
        }
    }

    public string Describe(Stat s)
    {
        int v = Get(s);
        string name = DisplayName(s);
        if (v <= 2) return name + ": не хватает";
        if (v <= 5) return name + ": есть, но неуверенно";
        if (v <= 8) return name + ": хорошо";
        return name + ": твёрдо";
    }
}
