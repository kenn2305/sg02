using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

public static class SpecialBoxes
{
    private static readonly ISpecialReward[] Rewards =
    {
        new GoldReward("gold", ReelRules.GoldRoll),
        new GoldReward("pack", ReelRules.GoldPack),
        new HealReward(),
        new TokenReward(),
        new CompleteReward(),
    };

    public static void MaybeDrop(ReelRun run, long stopped, bool lurking, double rate, double superShare)
    {
        if (run.SpecialReel >= 0 || Random.value >= rate) return;
        bool fake = lurking && Random.value < ReelRules.ImposterChance;
        if (Place(run, !fake && Random.value < superShare, stopped, fake))
            run.RecordBox("special", run.SpecialReel, run.SpecialSuper ? "super" : "special", "drop");
    }

    public static bool Place(ReelRun run, bool super, long avoid, bool fake)
    {
        long first = run.NextReel();
        var pool = new List<long>();
        bool onDebuff = Random.value < ReelRules.SpecialOnDebuff;
        for (long i = Math.Max(0, first - ReelRules.SpecialReach); i <= Math.Min(run.ReelCount - 1, first + ReelRules.SpecialReach); i++)
        {
            bool free = !run.Kinds.TryGetValue(i, out string kind) || kind.StartsWith("used_");
            if (i != run.BounceReel && i != avoid && (free || (kind == "debuff" && onDebuff))) pool.Add(i);
        }
        if (pool.Count == 0) return false;
        run.PlaceSpecial(pool[Random.Range(0, pool.Count)], super, fake);
        return true;
    }

    public static JObject Roll(ReelRun run)
    {
        int face = Pick(run.SpecialSuper ? ReelRules.RewardWeightsSuper : ReelRules.RewardWeights);
        if (run.SpecialImposter) return Bite(run, face);
        var reward = Rewards[face];
        var info = new JObject { ["face"] = face, ["kind"] = reward.Id };
        reward.Give(run, info, run.SpecialSuper);
        return info;
    }

    public static JObject Skip(ReelRun run)
    {
        int mult = run.SpecialSuper ? 2 : 1;
        var info = new JObject { ["gold"] = ReelRules.GoldSkip * mult, ["tokens"] = 0 };
        run.ChangeGold(ReelRules.GoldSkip * mult, "special_skip");
        if (Random.value < ReelRules.SkipTokenChance)
        {
            info["tokens"] = mult;
            run.AddTokens(mult, "special_skip");
        }
        return info;
    }

    public static void Use(ReelRun run)
    {
        run.Kinds[run.SpecialReel] = run.SpecialImposter ? "used_imposter" : run.SpecialSuper ? "used_super" : "used_special";
        run.ClearSpecial();
    }

    private static JObject Bite(ReelRun run, int face)
    {
        run.LoseGoldShare(ReelRules.ImposterGold, "imposter", out int taken);
        int damage = (int)Math.Ceiling(ReelRules.HpMax * ReelRules.ImposterDamage);
        int hurt = run.ChangeHp(-damage, "imposter");
        return new JObject { ["face"] = face, ["kind"] = "imposter", ["gold"] = -taken, ["hp"] = hurt };
    }

    private static int Pick(int[] weights)
    {
        int roll = Random.Range(1, weights.Sum() + 1);
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= weights[i];
            if (roll <= 0) return i;
        }
        return weights.Length - 1;
    }
}
