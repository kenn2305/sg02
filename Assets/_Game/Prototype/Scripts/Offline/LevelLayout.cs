using System;
using System.Collections.Generic;
using System.Linq;
using Random = UnityEngine.Random;

public static class LevelLayout
{
    public static long ReelsFor(long level) => level <= 5 ? 2 * level : 10 + (long)Math.Floor(4 * Math.Log(level / 5.0, 2) + 0.5);

    public static void GoTo(ReelRun run, long level)
    {
        run.BeginLevel(level, ReelsFor(level));
        BuildKinds(run);
    }

    public static void BuildKinds(ReelRun run)
    {
        bool held = run.SpecialReel >= 0;
        run.Kinds.Clear();
        run.ClearSpecial();
        int gap = run.Level >= ReelRules.BossLateFrom ? ReelRules.BossEveryLate : ReelRules.BossEvery;
        for (long i = 0; i < run.ReelCount; i++) if ((i + 1) % gap == 0) run.Kinds[i] = "boss";
        if (run.Level >= ReelRules.DebuffFrom)
        {
            var pool = new List<long>();
            for (long i = 0; i < run.ReelCount; i++) if (!run.Kinds.ContainsKey(i)) pool.Add(i);
            double share = Math.Min(ReelRules.HostileShareMax, ReelRules.HostileShare + ReelRules.HostileGrowth * (run.Level - ReelRules.DebuffFrom));
            int want = Math.Min((int)Math.Max(1, Math.Ceiling(run.ReelCount * share) - run.ReelCount / gap), HostileRoom(run));
            for (int n = 0; n < want && pool.Count > 0; n++) run.Kinds[Take(pool)] = "debuff";
        }
        if (held) SpecialBoxes.Place(run, run.SpecialSuper, -1, run.SpecialImposter);
    }

    public static int HostileRoom(ReelRun run) =>
        Math.Max(0, (int)Math.Floor(run.ReelCount * ReelRules.HostileMax) - run.Kinds.Values.Count(v => v == "boss" || v == "debuff"));

    public static int Infect(ReelRun run, double share, string source)
    {
        long first = run.NextReel();
        var pool = new List<long>();
        for (long i = first + 1; i < run.ReelCount; i++)
            if (!run.IsDone(i) && !run.Kinds.ContainsKey(i) && run.SpecialReel != i) pool.Add(i);
        int want = Math.Min((int)Math.Ceiling((run.ReelCount - first - 1) * share), HostileRoom(run)), turned = 0;
        for (int n = 0; n < want && pool.Count > 0; n++, turned++)
        {
            long box = Take(pool);
            run.Kinds[box] = "debuff";
            run.RecordBox("box", box, "debuff", source);
        }
        return turned;
    }

    public static string Haunt(ReelRun run, long reel)
    {
        if (run.Haunted <= 0 || run.Kinds.ContainsKey(reel) || run.SpecialReel == reel || HostileRoom(run) <= 0) return null;
        double roll = Random.value;
        string kind = roll < ReelRules.HauntBoss ? "boss" : roll < ReelRules.HauntBoss + ReelRules.HauntDebuff ? "debuff" : null;
        if (kind == null) return null;
        run.Kinds[reel] = kind;
        run.RecordBox("box", reel, kind, "haunted");
        return kind;
    }

    public static void RollBounce(ReelRun run, bool always)
    {
        long first = run.NextReel();
        if (run.BounceReel != first) run.StopBounce();
        bool hostile = run.Kinds.TryGetValue(first, out string kind) && (kind == "boss" || kind == "debuff");
        if (hostile || run.SpecialReel == first) { run.StopBounce(); return; }
        if (first < run.ReelCount && run.BounceReel < 0 && (always || Random.value < ReelRules.BounceChance)) run.Bounce(first);
    }

    public static long Take(List<long> pool)
    {
        int at = Random.Range(0, pool.Count);
        long box = pool[at];
        pool.RemoveAt(at);
        return box;
    }
}
