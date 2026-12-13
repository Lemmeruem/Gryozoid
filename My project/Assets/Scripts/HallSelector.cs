using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Чистая функция выбора зала испытаний (SPEC_02 §3.2).
/// Не наследуется от MonoBehaviour, не обращается к сцене и синглтонам —
/// поэтому полностью покрывается EditMode-тестами.
/// </summary>
public static class HallSelector
{
    /// <summary>
    /// Выбирает зал по слабой грани подопытного среди enabledHalls из конфига.
    /// Шаги 1–6 из SPEC_02 §3.2; крайний случай — SPEC_02 §6 (все залы заблокированы правилом повторов).
    /// Побочный эффект: записывает выбор в state.hallHistory и state.currentHall (шаг 6).
    /// </summary>
    public static Hall Select(RunState state, GameConfig cfg, Random rng)
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        if (cfg == null) throw new ArgumentNullException(nameof(cfg));
        if (rng == null) rng = new Random();

        if (cfg.enabledHalls == null || cfg.enabledHalls.Count == 0)
            cfg.EnsureEnabledHalls();

        List<Hall> allowed = new List<Hall>(cfg.enabledHalls);
        int maxSameInRow = cfg.maxSameHallInRow > 0 ? cfg.maxSameHallInRow : 2;

        // Шаги 1–2: грани включённых залов, отсортированные по возрастанию счёта (слабейшая первая).
        List<Face> faces = state.stats.FacesByWeakness(allowed);
        if (faces.Count == 0)
            faces.Add(Face.Physical);

        // Шаги 3–4: зал слабейшей грани; при ничьей — случайный из слабейших (rng).
        Face weakest = state.stats.WeakestFace(allowed, rng);
        Hall selected = PlayerStats.HallFor(weakest);

        // Шаг 5: если это привело бы к превышению maxSameHallInRow подряд — берём зал следующей по слабости грани.
        if (CountTrailingSame(state.hallHistory, selected) >= maxSameInRow)
        {
            Hall alternative = FindNextAllowedHall(faces, allowed, selected, maxSameInRow, state.hallHistory);
            if (alternative == selected)
            {
                // Крайний случай §6: все доступные залы заблокированы правилом повторов.
                LogWarning("HallSelector: все доступные залы заблокированы правилом повторов " +
                           "(maxSameHallInRow=" + maxSameInRow + "). Выбран единственный допустимый зал: " + selected + ".");
            }
            else
            {
                selected = alternative;
            }
        }

        // Шаг 6: запись выбора в состояние (автоматический выбор — forced = false).
        state.hallHistory.Add(new HallHistoryEntry(selected, false));
        state.currentHall = selected;

        return selected;
    }

    /// <summary>Сколько раз подряд в конце истории идёт указанный зал.
    /// Учитываются только записи entry.hall — forced и автоматические равноправны (SPEC_02 §4.1).</summary>
    public static int CountTrailingSame(List<HallHistoryEntry> history, Hall hall)
    {
        if (history == null || history.Count == 0) return 0;

        int count = 0;
        for (int i = history.Count - 1; i >= 0 && history[i].hall == hall; i--)
            count++;
        return count;
    }

    /// <summary>
    /// Ищет следующий по слабости зал, который не нарушит правило повторов.
    /// Возвращает fallbackHall, если ни один альтернативный зал не найден (крайний случай §6).
    /// </summary>
    static Hall FindNextAllowedHall(List<Face> facesByWeakness, List<Hall> allowed, Hall fallbackHall,
                                    int maxSameInRow, List<HallHistoryEntry> history)
    {
        foreach (Face f in facesByWeakness)
        {
            Hall candidate = PlayerStats.HallFor(f);
            if (!Contains(allowed, candidate)) continue;
            if (candidate == fallbackHall) continue;
            if (CountTrailingSame(history, candidate) >= maxSameInRow) continue;
            return candidate;
        }

        // Все залы либо заблокированы, либо альтернатив нет.
        return fallbackHall;
    }

    static bool Contains(List<Hall> halls, Hall hall)
    {
        for (int i = 0; i < halls.Count; i++)
            if (halls[i] == hall)
                return true;
        return false;
    }

    static void LogWarning(string message)
    {
        // Не тянем UnityEngine в чистую логику: в редакторе предупреждение уходит в консоль Unity
        // через Debug.LogWarning, вне редактора (тесты) — в стандартный вывод.
#if UNITY_5_3_OR_NEWER
        UnityEngine.Debug.LogWarning("[HallSelector] " + message);
#else
        Console.WriteLine("[HallSelector] WARNING: " + message);
#endif
    }
}
