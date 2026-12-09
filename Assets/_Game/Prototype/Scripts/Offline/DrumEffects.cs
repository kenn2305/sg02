using System;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

public interface IDrumEffect
{
    string Id { get; }
    void Apply(ReelRun run, JObject info);
}

public class DamageEffect : IDrumEffect
{
    private readonly int damage, tokens;
    public string Id { get; }

    public DamageEffect(string id, int damage, int tokens = 0)
    {
        Id = id;
        this.damage = damage;
        this.tokens = tokens;
    }

    public void Apply(ReelRun run, JObject info)
    {
        info["hp"] = run.ChangeHp(-damage, Id);
        if (tokens > 0) info["tokens"] = -run.LoseTokens(tokens, Id);
    }
}

public class ThiefEffect : IDrumEffect
{
    public string Id => "coin_thief";

    public void Apply(ReelRun run, JObject info)
    {
        run.LoseGoldShare(ReelRules.ThiefShare, Id, out int taken);
        info["gold"] = -taken;
        info["tokens"] = -run.LoseTokens(ReelRules.ThiefTokens, Id);
    }
}

public class TokenEffect : IDrumEffect
{
    private readonly int tokens;
    public string Id { get; }

    public TokenEffect(string id, int tokens)
    {
        Id = id;
        this.tokens = tokens;
    }

    public void Apply(ReelRun run, JObject info) => info["tokens"] = -run.LoseTokens(tokens, Id);
}

public class InfectEffect : IDrumEffect
{
    private readonly double share;
    public string Id { get; }

    public InfectEffect(string id, double share)
    {
        Id = id;
        this.share = share;
    }

    public void Apply(ReelRun run, JObject info) => info["boxes"] = LevelLayout.Infect(run, share, Id);
}

public class ReviveEffect : IDrumEffect
{
    public string Id { get; }

    public ReviveEffect(string id) => Id = id;

    public void Apply(ReelRun run, JObject info) => info["boxes"] = LevelLayout.Revive(run, Id);
}

public class CurseEffect : IDrumEffect
{
    private readonly int turns;
    private readonly Action<ReelRun, int> curse;
    public string Id { get; }

    public CurseEffect(string id, int turns, Action<ReelRun, int> curse)
    {
        Id = id;
        this.turns = turns;
        this.curse = curse;
    }

    public void Apply(ReelRun run, JObject info)
    {
        curse(run, turns);
        info["turns"] = turns;
    }
}

public class JackpotEffect : IDrumEffect
{
    public string Id => "win";

    public void Apply(ReelRun run, JObject info)
    {
        info["hp"] = run.Heal((int)Math.Ceiling(ReelRules.HpMax * ReelRules.WinHeal), Id);
        run.AddTokens(ReelRules.WinTokens, Id);
        info["tokens"] = ReelRules.WinTokens;
    }
}

public static class Drums
{
    private static readonly int BossDamage = (int)Math.Ceiling(ReelRules.HpMax * ReelRules.BossDamage);
    private static readonly IDrumEffect Jackpot = new JackpotEffect();

    private static readonly IDrumEffect[] MiniBoss =
    {
        new DamageEffect("sword", ReelRules.SwordDamage),
        new ThiefEffect(),
        new TokenEffect("card_lock", ReelRules.LockTokens),
        new InfectEffect("skull", ReelRules.SkullShare),
        new CurseEffect("poison", ReelRules.PoisonTurns, (run, turns) => run.CursePoison(turns)),
    };

    private static readonly IDrumEffect[] Boss =
    {
        new DamageEffect("red_sword", BossDamage),
        new DamageEffect("card_collector", BossDamage, ReelRules.CollectorTokens),
        new CurseEffect("haunted", ReelRules.HauntedTurns, (run, turns) => run.CurseHaunted(turns)),
        new ReviveEffect("zombie"),
        new CurseEffect("imposter", ReelRules.ImposterTurns, (run, turns) => run.CurseImposter(turns)),
        new CurseEffect("betrayer", ReelRules.BetrayerTurns, (run, turns) => run.CurseBetrayer(turns)),
    };

    // Which drum faces carry the effects and which the jackpot; the jackpots sit between the effects. The drum textures follow this layout.
    public readonly struct DrumFaces
    {
        public readonly int[] Effect, Jackpot;
        public DrumFaces(int[] effect, int[] jackpot) { Effect = effect; Jackpot = jackpot; }
    }

    public static readonly DrumFaces MiniBossFaces = new DrumFaces(new[] { 0, 2, 3, 5, 7 }, new[] { 1, 4, 6 });
    public static readonly DrumFaces BossFaces = new DrumFaces(new[] { 0, 1, 3, 4, 5, 7 }, new[] { 2, 6 });

    public static JObject Roll(ReelRun run, string kind)
    {
        var drum = kind == "boss" ? Boss : MiniBoss;
        double winChance = kind == "boss" ? ReelRules.BossWinChance : ReelRules.WinChance;
        var faces = kind == "boss" ? BossFaces : MiniBossFaces;
        bool win = Random.value < winChance;
        int pick = win ? Random.Range(0, faces.Jackpot.Length) : Random.Range(0, drum.Length);
        int face = win ? faces.Jackpot[pick] : faces.Effect[pick];
        var effect = win ? Jackpot : drum[pick];
        var info = new JObject { ["face"] = face, ["effect"] = effect.Id };
        effect.Apply(run, info);
        if (effect == Jackpot) run.ChangeGold((kind == "boss" ? ReelRules.GoldBoss : ReelRules.GoldDebuff) * ReelRules.WinGold, effect.Id);
        return info;
    }
}
