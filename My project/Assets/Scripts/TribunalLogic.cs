using System;
using System.Collections.Generic;

/// <summary>Сценонезависимые правила выбора пары и исходов Трибунала (SPEC_03 §5).</summary>
public static class TribunalLogic
{
    public struct TrialPair
    {
        public bool hasRealSubjects;
        public NpcId subjectA;
        public NpcId subjectB;

        public TrialPair(bool hasRealSubjects, NpcId subjectA, NpcId subjectB)
        {
            this.hasRealSubjects = hasRealSubjects;
            this.subjectA = subjectA;
            this.subjectB = subjectB;
        }
    }

    public static TrialPair SelectPair(
        int cycleIndex,
        int trialRealSubjectsFromCycle,
        IEnumerable<NpcId> eligible,
        IReadOnlyDictionary<NpcId, NpcState> states,
        System.Random rng)
    {
        var candidates = new List<NpcId>();
        if (cycleIndex >= trialRealSubjectsFromCycle && eligible != null && states != null)
        {
            foreach (NpcId id in eligible)
            {
                if (states.TryGetValue(id, out NpcState npc) && npc != null &&
                    cycleIndex >= npc.appearFromCycle && npc.status == NpcStatus.InBlock &&
                    !candidates.Contains(id))
                    candidates.Add(id);
            }
        }

        if (candidates.Count < 2)
            return new TrialPair(false, default(NpcId), default(NpcId));

        if (rng == null)
            throw new ArgumentNullException(nameof(rng));

        int firstIndex = rng.Next(candidates.Count);
        NpcId first = candidates[firstIndex];
        candidates.RemoveAt(firstIndex);
        NpcId second = candidates[rng.Next(candidates.Count)];
        return new TrialPair(true, first, second);
    }

    /// <summary>Вердикт 1/2: оставленный в боксе NPC жив, второй осуждён. 3: оба живы.</summary>
    public static List<NpcId> ResolveVerdict(TrialPair pair, int choice)
    {
        var condemned = new List<NpcId>();
        if (!pair.hasRealSubjects || choice == 3)
            return condemned;
        if (choice == 1)
            condemned.Add(pair.subjectB);
        else if (choice == 2)
            condemned.Add(pair.subjectA);
        return condemned;
    }

    /// <summary>Таймаут осуждает обоих только при реальной паре.</summary>
    public static List<NpcId> ResolveTimeout(TrialPair pair)
    {
        if (!pair.hasRealSubjects)
            return new List<NpcId>();
        return new List<NpcId> { pair.subjectA, pair.subjectB };
    }

    public static void ResetForNewRun(IDictionary<NpcId, NpcState> states)
    {
        if (states == null)
            return;
        foreach (NpcState npc in states.Values)
        {
            if (npc == null)
                continue;
            npc.status = NpcStatus.InBlock;
            npc.dialogueStage = 0;
        }
    }
}