using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// EditMode-тесты чистой функции HallSelector (SPEC_02 §3.3, §6, §7 п. 2–3).
/// Не зависят от сцены: работают только с RunState, GameConfig и System.Random.
/// </summary>
public class HallSelectorTests
{
    RunState _state;
    GameConfig _cfg;

    [SetUp]
    public void SetUp()
    {
        _state = new RunState();
        _state.stats = new PlayerStats();
        _state.hallHistory = new List<HallHistoryEntry>();
        _cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
        _cfg.maxSameHallInRow = 2;
        _cfg.enabledHalls = new List<Hall> { Hall.Press, Hall.Tribunal };
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(_cfg);
        _cfg = null;
        _state = null;
    }

    /// <summary>Детерминированный rng, чтобы исход ничьей был предсказуем.</summary>
    static Random Seeded(int seed) => new Random(seed);

    // ─── Таблица SPEC_02 §3.3 ────────────────────────────────────────────────

    [Test]
    public void Scene1_MightWeak_SelectsPress()
    {
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 3);

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Press, result, "Physical (Might=1) слабее Moral (Resolve=3) → Пресс");
    }

    [Test]
    public void Scene2_ResolveWeak_SelectsTribunal()
    {
        _state.stats.Set(Stat.Might, 3);
        _state.stats.Set(Stat.Resolve, 1);

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Tribunal, result, "Moral (Resolve=1) слабее Physical (Might=3) → Трибунал");
    }

    [Test]
    public void Scene3_Tie_ReturnsOneOfBoth()
    {
        bool sawPress = false, sawTribunal = false;
        for (int seed = 0; seed < 20; seed++)
        {
            var state = new RunState();
            state.stats.Set(Stat.Might, 2);
            state.stats.Set(Stat.Resolve, 2);
            Hall h = HallSelector.Select(state, _cfg, Seeded(seed));
            Assert.IsTrue(h == Hall.Press || h == Hall.Tribunal, "Ничья → только доступные залы");
            if (h == Hall.Press) sawPress = true;
            if (h == Hall.Tribunal) sawTribunal = true;
        }

        Assert.IsTrue(sawPress && sawTribunal, "При ничьей должны встречаться оба зала (случайный выбор)");
    }

    [Test]
    public void Scene4_PressTwiceInRow_SelectsTribunal()
    {
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 3);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Tribunal, result, "Третий Press подряд запрещён (maxSameHallInRow=2)");
    }

    [Test]
    public void Scene5_HistoryTribunalPress_SelectsPress()
    {
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 3);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Tribunal));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Press, result, "Правило повторов не срабатывает: последние два зала разные");
    }

    [Test]
    public void Scene6_HistoryPressTribunalPress_SelectsPress()
    {
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 3);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Tribunal));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Press, result, "Последние два зала разные → правило не срабатывает");
    }

    // ─── Крайний случай SPEC_02 §6 ───────────────────────────────────────────

    [Test]
    public void OnlyOneEnabledHall_AlwaysSelectsIt_EvenIfRepeatRuleBlocks()
    {
        _cfg.enabledHalls = new List<Hall> { Hall.Press };

        Hall first = HallSelector.Select(_state, _cfg, Seeded(1));
        Hall second = HallSelector.Select(_state, _cfg, Seeded(2));
        Hall third = HallSelector.Select(_state, _cfg, Seeded(3));

        Assert.AreEqual(Hall.Press, first);
        Assert.AreEqual(Hall.Press, second);
        Assert.AreEqual(Hall.Press, third, "Единственный доступный зал выбирается, правило повторов игнорируется (§6)");
    }

    // ─── Симуляция 50 циклов (SPEC_02 §7 п. 3) ───────────────────────────────

    [Test]
    public void Simulation50Cycles_OnlyPressAndTribunal_NeverMoreThanTwoSameInRow()
    {
        var rng = Seeded(12345);
        var history = new List<Hall>();

        _state.stats.Set(Stat.Might, 4);
        _state.stats.Set(Stat.Resolve, 2);

        for (int i = 0; i < 50; i++)
        {
            Hall h = HallSelector.Select(_state, _cfg, rng);
            history.Add(h);

            Assert.AreNotEqual(Hall.Amphitheater, h, "Амфитеатр выключен в enabledHalls");
            Assert.AreNotEqual(Hall.Labyrinth, h, "Лабиринт выключен в enabledHalls");
        }

        Assert.AreEqual(50, _state.hallHistory.Count, "Шаг 6: каждый выбор пишется в hallHistory");

        for (int i = 2; i < history.Count; i++)
        {
            bool threeInRow = history[i] == history[i - 1] && history[i] == history[i - 2];
            Assert.IsFalse(threeInRow, "Не более maxSameHallInRow (=2) подряд; нарушение на позиции " + i);
        }
    }

    // ─── Шаг 6 и учёт истории (контракт dev-панели) ──────────────────────────

    [Test]
    public void Select_WritesChoiceIntoHallHistoryAndCurrentHall()
    {
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 4);

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(1, _state.hallHistory.Count, "Выбор записан в историю");
        Assert.AreEqual(result, _state.hallHistory[0].hall, "В историю записан именно выбранный зал");
        Assert.IsFalse(_state.hallHistory[0].forced, "Автоматический выбор пишет forced = false");
        Assert.AreEqual(result, _state.currentHall, "currentHall обновлён");
    }

    [Test]
    public void ExternallyRecordedHistory_IsRespected()
    {
        // Эквивалент «после принудительного выбора история обновлена»:
        // история, записанная извне, участвует в правиле повторов.
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 5);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press));

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Tribunal, result, "История, записанная извне, уважается правилом повторов");
    }

    // ─── SPEC_02 §7 п. 2: forced-запись учитывается правилом повторов ────────

    [Test]
    public void ForcedEntries_AreRecordedAndRespectedByRepeatRule()
    {
        // Симуляция двух нажатий F5 (ForceSelectHall(Press)) — записи forced = true.
        _state.stats.Set(Stat.Might, 1);   // слабейшая грань → Press
        _state.stats.Set(Stat.Resolve, 5);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press, true));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press, true));

        Assert.IsTrue(_state.hallHistory[0].forced, "ForceSelectHall пишет forced = true");
        Assert.AreEqual(2, _state.hallHistory.Count, "История не очищалась принудительным выбором");

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Tribunal, result,
            "Две forced-записи Press учитываются правилом повторов: третий Press подряд запрещён");

        Assert.AreEqual(3, _state.hallHistory.Count, "Автовыбор добавил запись к истории (не заменил)");
        Assert.AreEqual(Hall.Tribunal, _state.hallHistory[2].hall);
        Assert.IsFalse(_state.hallHistory[2].forced, "Запись автовыбора имеет forced = false");
    }

    [Test]
    public void MixedForcedAndAutoEntries_AreTreatedEqually()
    {
        // forced(Press) + auto(Press) = два Press подряд → третий запрещён.
        _state.stats.Set(Stat.Might, 1);
        _state.stats.Set(Stat.Resolve, 5);
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press, true));
        _state.hallHistory.Add(new HallHistoryEntry(Hall.Press, false));

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreEqual(Hall.Tribunal, result,
            "Смешанная история forced/auto считается одинаково: 2 Press подряд → Tribunal");
    }

    [Test]
    public void CountTrailingSame_IgnoresForcedFlag()
    {
        var history = new List<HallHistoryEntry>
        {
            new HallHistoryEntry(Hall.Tribunal),
            new HallHistoryEntry(Hall.Press, true),
            new HallHistoryEntry(Hall.Press, false),
            new HallHistoryEntry(Hall.Press, true)
        };

        Assert.AreEqual(3, HallSelector.CountTrailingSame(history, Hall.Press),
            "CountTrailingSame считает все записи entry.hall независимо от forced");
    }

    // ─── Грани выключенных залов игнорируются (SPEC_02 §3.1) ─────────────────

    [Test]
    public void DisabledHallFace_IsIgnored()
    {
        // Харизма — самая слабая, но Амфитеатр выключен → грань Social игнорируется.
        _state.stats.Set(Stat.Charisma, 0);
        _state.stats.Set(Stat.Might, 5);
        _state.stats.Set(Stat.Resolve, 5);

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.AreNotEqual(Hall.Amphitheater, result,
            "Грань выключенного зала (Social→Amphitheater) не выбирается");
        Assert.IsTrue(result == Hall.Press || result == Hall.Tribunal,
            "При равных Might/Resolve выбор идёт только между включёнными залами");
    }

    // ─── Пустой enabledHalls → страховка DefaultHalls ────────────────────────

    [Test]
    public void EmptyEnabledHalls_FallsBackToDefaults()
    {
        _cfg.enabledHalls = new List<Hall>();

        Hall result = HallSelector.Select(_state, _cfg, Seeded(1));

        Assert.IsTrue(result == Hall.Press || result == Hall.Tribunal,
            "Пустой список → страховка {Press, Tribunal} (EnsureEnabledHalls)");
    }
}
