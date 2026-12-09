using System;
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
        info["free"] = (int)Math.Ceiling(run.ReelCount * share);
    }
}
