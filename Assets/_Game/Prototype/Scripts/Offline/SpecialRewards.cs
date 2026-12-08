using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public interface ISpecialReward
{
    string Id { get; }
    void Give(ReelRun run, JObject info, bool super);
}

public class GoldReward : ISpecialReward
{
    private readonly int amount;
    public string Id { get; }

    public GoldReward(string id, int amount)
    {
        Id = id;
        this.amount = amount;
    }

    public void Give(ReelRun run, JObject info, bool super)
    {
        int pay = amount * (super ? 2 : 1);
        run.ChangeGold(pay, Id);
        info["gold"] = pay;
    }
}

public class HealReward : ISpecialReward
{
    public string Id => "heal";

    public void Give(ReelRun run, JObject info, bool super) =>
        info["hp"] = run.Heal(super ? ReelRules.HpMax : ReelRules.HealSmall, Id);
}

public class TokenReward : ISpecialReward
{
    public string Id => "tokens";

    public void Give(ReelRun run, JObject info, bool super)
    {
        if (super)
        {
            run.StartRain(ReelRules.RainTurns);
            info["turns"] = ReelRules.RainTurns;
            return;
        }
        run.AddTokens(ReelRules.TokenBonus, Id);
        info["tokens"] = ReelRules.TokenBonus;
    }
}

public class CompleteReward : ISpecialReward
{
    public string Id => "complete";

    public void Give(ReelRun run, JObject info, bool super)
    {
        double share = super ? ReelRules.CompleteShareSuper : ReelRules.CompleteShare;
        info["solved"] = Solve(run, (int)Math.Ceiling(run.ReelCount * share));
    }

    private static JArray Solve(ReelRun run, int want)
    {
        var pool = new List<long>();
        for (long i = 0; i < run.ReelCount; i++) if (!run.IsDone(i) && i != run.SpecialReel) pool.Add(i);
        var picked = new List<long>();
        for (int n = 0; n < want && pool.Count > 0; n++) picked.Add(LevelLayout.Take(pool));
        picked.Sort();
        var solved = new JArray();
        foreach (long i in picked)
        {
            run.MarkDone(i);
            var box = new JObject { ["box"] = i + 1 };
            if (run.Kinds.TryGetValue(i, out string kind)) box["kind"] = kind;
            solved.Add(box);
        }
        return solved;
    }
}
