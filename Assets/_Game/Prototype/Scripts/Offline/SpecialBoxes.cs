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

    public static void Drop(ReelRun run, bool lurking, double superShare)
    {
        if (run.SpecialReel >= 0) return;
        bool fake = lurking && Random.value < ReelRules.ImposterChance;
        if (Place(run, !fake && Random.value < superShare, fake))
            run.RecordBox("special", run.SpecialReel, run.SpecialSuper ? "super" : "special", "drop");
    }

    public static bool Place(ReelRun run, bool super, bool fake)
    {
        var pool = LevelLayout.Ahead(run);
        if (pool.Count == 0) return false;
        run.PlaceSpecial(LevelLayout.Take(pool), super, fake);
        return true;
    }

    public static JObject Open(ReelRun run, bool free)
    {
        bool super = run.SpecialSuper;
        var weights = super ? ReelRules.RewardWeightsSuper : ReelRules.RewardWeights;
        int face = Pick(free ? weights.Take(weights.Length - 1).ToArray() : weights);
        JObject info;
        if (run.SpecialImposter) info = free ? new JObject { ["face"] = face, ["kind"] = "dodged" } : Bite(run, face);
        else
        {
            var reward = Rewards[face];
            info = new JObject { ["face"] = face, ["kind"] = reward.Id };
            reward.Give(run, info, super);
            var betrayed = run.Betray();
            if (betrayed != null) info["betrayed"] = betrayed;
        }
        info["cleansed"] = super ? run.Cleanse(ReelRules.CleanseSuper) : 0;
        info["super"] = super;
        return info;
    }

    public static JArray FreeSolve(ReelRun run, int want, Action spawn)
    {
        var solved = new JArray();
        for (int n = 0; n < want && run.Done.Count < run.ReelCount && run.Hp > 0; n++)
        {
            long box = run.NextReel();
            int from = run.Events.Count;
            var entry = new JObject { ["box"] = box + 1 };
            if (run.SpecialReel == box)
            {
                entry["kind"] = run.SpecialSuper ? "super" : "special";
                entry["special"] = Open(run, true);
                run.MarkDone(box);
                Use(run);
            }
            else
            {
                bool hostile = run.Kinds.TryGetValue(box, out string kind) && (kind == "boss" || kind == "debuff");
                if (hostile) entry["kind"] = kind;
                run.MarkDone(box);
                if (!hostile) run.AddTokens(ReelRules.FreeTokens, "free");
            }
            spawn();
            Tag(run, from, box);
            solved.Add(entry);
        }
        return solved;
    }

    public static void Tag(ReelRun run, int from, long box)
    {
        for (int i = from; i < run.Events.Count; i++) run.Events[i]["at"] = box;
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
