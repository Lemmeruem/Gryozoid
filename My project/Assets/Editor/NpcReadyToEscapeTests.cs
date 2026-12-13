using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// EditMode-тесты вычисления readyToEscape (SPEC_03 §4, §8 п. 5–6).
/// Не зависят от сцены: проверяют чистую функцию NpcState.ComputeReadyToEscape
/// и метод экземпляра IsReadyToEscape.
/// </summary>
public class NpcReadyToEscapeTests
{
    const int DefaultRequiredStage = 2; // значение по умолчанию GameConfig (не константа логики)

    // ─── Формула: (dialogueStage >= requiredStage) && (status != Condemned) ──

    [Test]
    public void StageBelowRequired_InBlock_NotReady()
    {
        var npc = new NpcState(NpcId.Artem, 1, NpcStatus.InBlock, dialogueStage: 1);

        Assert.IsFalse(npc.IsReadyToEscape(2), "stage 1 < required 2 → не готов");
        Assert.IsFalse(NpcState.ComputeReadyToEscape(1, 2, NpcStatus.InBlock));
    }

    [Test]
    public void StageEqualsRequired_InBlock_Ready()
    {
        var npc = new NpcState(NpcId.Artem, 1, NpcStatus.InBlock, dialogueStage: 2);

        Assert.IsTrue(npc.IsReadyToEscape(2), "stage 2 == required 2 → готов");
        Assert.IsTrue(NpcState.ComputeReadyToEscape(2, 2, NpcStatus.InBlock));
    }

    [Test]
    public void StageAboveRequired_InBlock_Ready()
    {
        var npc = new NpcState(NpcId.Artem, 1, NpcStatus.InBlock, dialogueStage: 5);

        Assert.IsTrue(npc.IsReadyToEscape(2), "stage 5 > required 2 → готов");
        Assert.IsTrue(NpcState.ComputeReadyToEscape(5, 2, NpcStatus.InBlock));
    }

    [Test]
    public void Condemned_NeverReady_EvenWithHighStage()
    {
        var npc = new NpcState(NpcId.Ilya, 2, NpcStatus.Condemned, dialogueStage: 99);

        Assert.IsFalse(npc.IsReadyToEscape(2), "осуждённый NPC не может быть готов");
        Assert.IsFalse(NpcState.ComputeReadyToEscape(99, 2, NpcStatus.Condemned));
        Assert.IsFalse(NpcState.ComputeReadyToEscape(2, 2, NpcStatus.Condemned));
        Assert.IsFalse(NpcState.ComputeReadyToEscape(0, 0, NpcStatus.Condemned),
            "даже при requiredStage = 0 осуждённый не готов");
    }

    // ─── Индивидуальный порог requiredStage влияет на результат ──────────────

    [Test]
    public void IndividualRequiredStage_AffectsResult()
    {
        var npc = new NpcState(NpcId.Savely, 2, NpcStatus.InBlock, dialogueStage: 2);

        // При пороге 2 — готов, при пороге 3 — нет. Тот же NPC, та же стадия.
        Assert.IsTrue(npc.IsReadyToEscape(2), "порог 2: stage 2 → готов");
        Assert.IsFalse(npc.IsReadyToEscape(3), "порог 3: stage 2 → не готов");
    }

    [Test]
    public void ZeroRequiredStage_InBlock_AlwaysReady()
    {
        var npc = new NpcState(NpcId.Max, 3, NpcStatus.InBlock, dialogueStage: 0);

        Assert.IsTrue(npc.IsReadyToEscape(0), "requiredStage = 0 → готов при любой стадии");
    }

    // ─── Границы: stage 0 и большие пороги ───────────────────────────────────

    [Test]
    public void StageZero_WithPositiveRequirement_NotReady()
    {
        var npc = new NpcState(NpcId.Ruslan, 1, NpcStatus.InBlock);

        Assert.AreEqual(0, npc.dialogueStage, "новая запись начинается со stage 0");
        Assert.IsFalse(npc.IsReadyToEscape(DefaultRequiredStage));
    }

    [Test]
    public void HighRequirement_NotMetByDefaultStage()
    {
        Assert.IsFalse(NpcState.ComputeReadyToEscape(2, 5, NpcStatus.InBlock),
            "stage 2 < required 5 → не готов");
        Assert.IsTrue(NpcState.ComputeReadyToEscape(5, 5, NpcStatus.InBlock),
            "stage 5 == required 5 → готов");
    }

    // ─── Соответствие значений по умолчанию из GameConfig (SPEC_03 §3–§4) ────

    [Test]
    public void DefaultNpcConfigValues_MatchSpec()
    {
        List<GameConfig.NpcConfigEntry> defaults = GameConfig.DefaultNpcConfig();

        Assert.AreEqual(5, defaults.Count, "в таблице 5 NPC");

        AssertEntry(defaults, NpcId.Artem, 1, 2);
        AssertEntry(defaults, NpcId.Ruslan, 1, 2);
        AssertEntry(defaults, NpcId.Ilya, 2, 2);
        AssertEntry(defaults, NpcId.Savely, 2, 2);
        AssertEntry(defaults, NpcId.Max, 3, 2);
    }

    static void AssertEntry(List<GameConfig.NpcConfigEntry> list, NpcId id, int appear, int required)
    {
        GameConfig.NpcConfigEntry entry = list.Find(e => e != null && e.id == id);
        Assert.IsNotNull(entry, "запись для " + id + " присутствует");
        Assert.AreEqual(appear, entry.appearFromCycle, id + ": appearFromCycle");
        Assert.AreEqual(required, entry.requiredStage, id + ": requiredStage");
    }

    // ─── warnedAboutBlast не должно быть (SPEC_03 §4, §9) ────────────────────

    [Test]
    public void NpcState_HasNoWarnedAboutBlastField()
    {
        var fields = typeof(NpcState).GetFields(
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance);

        foreach (var f in fields)
            Assert.AreNotEqual("warnedAboutBlast", f.Name,
                "поле warnedAboutBlast не должно быть добавлено в этой карточке");
    }
}
