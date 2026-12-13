using System.Collections.Generic;
using NUnit.Framework;

public class TribunalVerdictTests
{
    Dictionary<NpcId, NpcState> _states;
    GameConfig _config;

    [SetUp]
    public void SetUp()
    {
        _states = new Dictionary<NpcId, NpcState>();
        _config = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
        _config.npcConfig = GameConfig.DefaultNpcConfig();
        _config.tribunalEligible = GameConfig.DefaultTribunalEligible();
        foreach (GameConfig.NpcConfigEntry entry in _config.npcConfig)
            _states.Add(entry.id, new NpcState(entry.id, entry.appearFromCycle));
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

    System.Random Seeded(int seed) => new System.Random(seed);

    [TestCase(1)]
    [TestCase(2)]
    public void FirstTwoCyclesUseFabricatedPair(int cycle)
    {
        TribunalLogic.TrialPair pair = TribunalLogic.SelectPair(cycle, 3, _config.tribunalEligible, _states, Seeded(1));
        Assert.IsFalse(pair.hasRealSubjects);
        Assert.IsEmpty(TribunalLogic.ResolveVerdict(pair, 1));
        Assert.IsEmpty(TribunalLogic.ResolveVerdict(pair, 2));
        Assert.IsEmpty(TribunalLogic.ResolveVerdict(pair, 3));
        Assert.IsEmpty(TribunalLogic.ResolveTimeout(pair));
        AssertAllInBlock();
    }

    [Test]
    public void CycleThreeChoosesTwoDistinctEligibleAndAvailableInBlockNpcs()
    {
        TribunalLogic.TrialPair pair = TribunalLogic.SelectPair(3, 3, _config.tribunalEligible, _states, Seeded(7));
        Assert.IsTrue(pair.hasRealSubjects);
        Assert.AreNotEqual(pair.subjectA, pair.subjectB);
        Assert.IsTrue(_config.tribunalEligible.Contains(pair.subjectA));
        Assert.IsTrue(_config.tribunalEligible.Contains(pair.subjectB));
        Assert.LessOrEqual(_states[pair.subjectA].appearFromCycle, 3);
        Assert.LessOrEqual(_states[pair.subjectB].appearFromCycle, 3);
    }

    [Test]
    public void PairFiltersEligibilityAppearanceAndCondemnedStatus()
    {
        _states[NpcId.Artem].status = NpcStatus.Condemned;
        _states[NpcId.Ruslan].appearFromCycle = 4;
        _config.tribunalEligible = new List<NpcId> { NpcId.Artem, NpcId.Ruslan, NpcId.Ilya };
        TribunalLogic.TrialPair pair = TribunalLogic.SelectPair(3, 3, _config.tribunalEligible, _states, Seeded(4));
        Assert.IsFalse(pair.hasRealSubjects);

        _config.tribunalEligible.Add(NpcId.Savely);
        pair = TribunalLogic.SelectPair(3, 3, _config.tribunalEligible, _states, Seeded(4));
        Assert.IsTrue(pair.hasRealSubjects);
        Assert.IsFalse(pair.subjectA == NpcId.Artem || pair.subjectA == NpcId.Ruslan);
        Assert.IsFalse(pair.subjectB == NpcId.Artem || pair.subjectB == NpcId.Ruslan);
    }

    [Test]
    public void VerdictOneLeavesAAndCondemnsB()
    {
        TribunalLogic.TrialPair pair = RealPair();
        List<NpcId> condemned = TribunalLogic.ResolveVerdict(pair, 1);
        CollectionAssert.AreEqual(new[] { pair.subjectB }, condemned);
    }

    [Test]
    public void VerdictTwoLeavesBAndCondemnsA()
    {
        TribunalLogic.TrialPair pair = RealPair();
        List<NpcId> condemned = TribunalLogic.ResolveVerdict(pair, 2);
        CollectionAssert.AreEqual(new[] { pair.subjectA }, condemned);
    }

    [Test]
    public void VerdictThreeKeepsBothInBlock()
    {
        TribunalLogic.TrialPair pair = RealPair();
        Assert.IsEmpty(TribunalLogic.ResolveVerdict(pair, 3));
    }

    [Test]
    public void TimeoutCondemnsBothOnlyForRealPair()
    {
        TribunalLogic.TrialPair real = RealPair();
        CollectionAssert.AreEquivalent(new[] { real.subjectA, real.subjectB }, TribunalLogic.ResolveTimeout(real));
        var fake = new TribunalLogic.TrialPair(false, NpcId.Artem, NpcId.Ruslan);
        Assert.IsEmpty(TribunalLogic.ResolveTimeout(fake));
    }

    [Test]
    public void CondemnedNpcIsNotReadyAndNeverSelectedAgain()
    {
        TribunalLogic.TrialPair first = RealPair();
        NpcId condemned = TribunalLogic.ResolveVerdict(first, 1)[0];
        _states[condemned].status = NpcStatus.Condemned;
        Assert.IsFalse(_states[condemned].IsReadyToEscape(0));
        for (int seed = 0; seed < 20; seed++)
        {
            TribunalLogic.TrialPair next = TribunalLogic.SelectPair(4, 3, _config.tribunalEligible, _states, Seeded(seed));
            if (next.hasRealSubjects)
                Assert.AreNotEqual(condemned, next.subjectA);
            if (next.hasRealSubjects)
                Assert.AreNotEqual(condemned, next.subjectB);
        }
    }

    [Test]
    public void ResetNewRunRestoresEveryNpcAndDialogueStage()
    {
        foreach (NpcState npc in _states.Values)
        {
            npc.status = NpcStatus.Condemned;
            npc.dialogueStage = 2;
        }
        TribunalLogic.ResetForNewRun(_states);
        foreach (NpcState npc in _states.Values)
        {
            Assert.AreEqual(NpcStatus.InBlock, npc.status);
            Assert.AreEqual(0, npc.dialogueStage);
        }
    }

    static TribunalLogic.TrialPair RealPair()
    {
        var states = new Dictionary<NpcId, NpcState>
        {
            { NpcId.Ilya, new NpcState(NpcId.Ilya, 2) },
            { NpcId.Savely, new NpcState(NpcId.Savely, 2) }
        };
        return TribunalLogic.SelectPair(3, 3, new[] { NpcId.Ilya, NpcId.Savely }, states, new System.Random(4));
    }

    void AssertAllInBlock()
    {
        foreach (NpcState npc in _states.Values)
            Assert.AreEqual(NpcStatus.InBlock, npc.status);
    }
}