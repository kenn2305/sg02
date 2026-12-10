using System;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

public class LocalReelServer
{
    public ReelRun Run { get; } = new ReelRun();

    private bool alwaysHit, alwaysBounce, endlessHealth, endlessTokens;
    private double? godSpecialRate, godSuperChance;

    private double SpecialRate => godSpecialRate ?? ReelRules.SpecialChance;
    private double SuperShare => godSuperChance ?? ReelRules.SuperChance;

    public LocalReelServer() => LevelLayout.BuildKinds(Run);

    public JObject Start()
    {
        Begin();
        var o = Info();
        o["session_id"] = "offline";
        return o;
    }

    public JObject Stop(long reel)
    {
        Begin();
        if (reel < 0 || reel >= Run.ReelCount) return Error("Invalid reel");
        if (Run.IsDone(reel)) return Error("This reel is already correct");
        if (reel != Run.NextReel()) return Error("Solve the earlier reels first");
        if (Run.Hp <= 0) return Error("Out of health: use the token bar");
        if (Run.LastMiss == reel) return Error("Reroll this reel first");
        if (Run.SpecialReel == reel) return Error("Roll or skip the Special box with reel_action");

        Run.Kinds.TryGetValue(reel, out string kind);
        bool bounced = Run.BounceReel == reel;
        JObject effect = null;
        int symbol;
        bool correct = true;

        if (kind == "debuff" || kind == "boss")
        {
            effect = Drums.Roll(Run, kind);
            symbol = (int)effect["face"];
        }
        else
        {
            symbol = bounced || alwaysHit || Run.DrawHit() ? Run.Target : (Run.Target + Random.Range(1, 8)) % 8;
            correct = symbol == Run.Target;
        }

        if (correct) Solve(reel, effect == null);
        else Miss(reel);

        int cleansed = bounced && effect == null ? Run.Cleanse(ReelRules.CleanseBounce) : 0;
        string caught = effect != null ? (string)effect["effect"] : null;
        if (caught != "poison") Run.SpendPoisonTurn();
        if (caught != "haunted") Run.SpendHauntedTurn();
        bool lurking = caught != "imposter" && Run.SpendImposterTurn();
        if (Run.SpendRainTurn()) Run.AddTokens(1, "rain");
        ApplyGod();
        bool dead = DieIfEmpty();

        bool clear = !dead && FinishLevel();
        if (!dead && !clear)
        {
            if (correct) Grow(lurking);
            LevelLayout.RollBounce(Run, alwaysBounce);
        }

        var o = Info();
        o["symbol"] = symbol;
        o["hit"] = bounced;
        o["cleansed"] = cleansed;
        o["correct"] = correct;
        if (effect != null) o["effect"] = effect;
        o["kind"] = kind;
        o["level_clear"] = clear;
        o["dead"] = dead;
        return o;
    }

    public JObject Action(long reel, string action, int card = -1, int to = -1)
    {
        Begin();
        switch (action)
        {
            case "special_roll": return RollSpecial(reel);
            case "special_skip": return SkipSpecial(reel);
            case "shop_reroll": return ShopReroll();
            case "card_buy": return Card(action, Run.BuyCard(card));
            case "card_sell": return Card(action, Run.SellCard(card));
            case "card_move": return Card(action, Run.MoveCard(card, to));
        }
        if (reel != Run.NextReel() || reel >= Run.ReelCount) return Error("Invalid reel");
        switch (action)
        {
            case "reroll": return Reroll(reel);
            case "skip": return SpendTokens(reel);
            default: return Error("Unknown action");
        }
    }

    public JObject SetLevel(long value)
    {
        Begin();
        if (value < 1 || value > ReelRules.MaxLevel) return Error("level is out of range");
        Run.ClearSpecial();
        LevelLayout.GoTo(Run, value);
        if (Run.Hp <= 0) Run.SetHp(ReelRules.HpMax);
        return Info();
    }

    public JObject Debug(JObject p)
    {
        Begin();
        if (p["always_hit"] != null) alwaysHit = (bool)p["always_hit"];
        if (p["always_bounce"] != null) alwaysBounce = (bool)p["always_bounce"];
        if (p["endless_health"] != null) endlessHealth = (bool)p["endless_health"];
        if (p["endless_tokens"] != null) endlessTokens = (bool)p["endless_tokens"];
        if (p["hp"] != null) Run.SetHp(Math.Max(0, Math.Min(ReelRules.HpMax, (int)p["hp"])));
        if (p["tokens"] != null) Run.SetTokens(Math.Max(0, Math.Min(ReelRules.TokenCap, (int)p["tokens"])));
        if (p["gold"] != null) Run.SetGold((int)p["gold"]);
        if (p["special_rate"] != null) godSpecialRate = Math.Max(0, Math.Min(1, (double)p["special_rate"]));
        if (p["super_chance"] != null) godSuperChance = Math.Max(0, Math.Min(1, (double)p["super_chance"]));
        Spawn((string)p["spawn"]);
        ApplyGod();
        LevelLayout.RollBounce(Run, alwaysBounce);
        return Info();
    }

    private void Spawn(string kind)
    {
        long first = Run.NextReel();
        if (first >= Run.ReelCount) return;
        bool hostile = kind == "boss" || kind == "debuff";
        if (!hostile && kind != "special" && kind != "super" && kind != "imposter") return;
        if (Run.SpecialReel == first) Run.ClearSpecial();
        Run.StopBounce();
        if (hostile)
        {
            Run.Kinds[first] = kind;
            return;
        }
        Run.Kinds.Remove(first);
        Run.PlaceSpecial(first, kind == "super", kind == "imposter");
    }

    private JObject RollSpecial(long reel)
    {
        if (Run.SpecialReel < 0 || Run.SpecialReel != reel) return Error("No Special box here");
        if (Run.Hp <= 0) return Error("Out of health: use the token bar");
        var info = SpecialBoxes.Open(Run, false);
        Run.MarkDone(reel);
        SpecialBoxes.Use(Run);
        if (Run.Hp > 0)
        {
            int from = Run.Events.Count;
            Grow(Run.Imposter > 0);
            SpecialBoxes.Tag(Run, from, reel);
            if (info["free"] != null) info["solved"] = SpecialBoxes.FreeSolve(Run, (int)info["free"], () => Grow(Run.Imposter > 0));
        }
        ApplyGod();
        bool dead = DieIfEmpty();
        bool clear = !dead && FinishLevel();
        return Acted("special_roll", clear, dead, info);
    }

    private JObject SkipSpecial(long reel)
    {
        if (Run.SpecialReel < 0 || Run.SpecialReel != reel) return Error("No Special box here");
        if (Run.Hp <= 0) return Error("Out of health: use the token bar");
        bool super = Run.SpecialSuper;
        var info = SpecialBoxes.Skip(Run);
        info["super"] = super;
        info["imposter"] = Run.SpecialImposter;
        Run.MarkDone(reel);
        SpecialBoxes.Use(Run);
        ApplyGod();
        return Acted("special_skip", FinishOrGrow(), false, info);
    }

    private JObject ShopReroll()
    {
        if (Run.Gold - Run.ShopPrice < ReelRules.GoldFloor) return Error("Not enough gold");
        Run.BuyShopReroll();
        Run.RollOffers();
        return Acted("shop_reroll", false, false, null);
    }

    private JObject Card(string action, string refused) => refused != null ? Error(refused) : Acted(action, false, false, null);

    private JObject Reroll(long reel)
    {
        if (Run.LastMiss != reel) return Error("This reel was not missed");
        if (Run.Hp <= 0) return Error("Out of health: use the token bar");
        if (Run.Poison > 0) Run.LoseGoldShare(ReelRules.PoisonShare, "poison", out _);
        Run.ClearMiss();
        string turned = LevelLayout.Haunt(Run, reel);
        var o = Acted("reroll", false, false, null);
        if (turned != null) o["haunted_turned"] = turned;
        return o;
    }

    private JObject SpendTokens(long reel)
    {
        bool miniBoss = Run.Kinds.TryGetValue(reel, out string kind) && kind == "debuff";
        if (Run.Hp > 0 && Run.LastMiss != reel && !miniBoss) return Error("This reel was not missed");
        if (Run.Tokens < ReelRules.TokenCap) return Error("The token bar is not full");
        Run.SpendTokens("skip");
        Run.Heal(ReelRules.SkipHeal, "skip");
        Run.Solve(reel);
        ApplyGod();
        return Acted("skip", FinishOrGrow(), false, null);
    }

    private JObject Acted(string action, bool clear, bool dead, JObject special)
    {
        var o = Info();
        o["action"] = action;
        o["level_clear"] = clear;
        o["dead"] = dead;
        if (special != null) o["special"] = special;
        return o;
    }

    private void Solve(long reel, bool paysToken)
    {
        Run.Solve(reel);
        if (paysToken && Random.value < ReelRules.TokenOnHit) Run.AddTokens(1, "hit");
    }

    private void Miss(long reel)
    {
        Run.ChangeHp(-ReelRules.MissDamage, "miss");
        Run.Miss(reel);
        if (Random.value < ReelRules.TokenOnMiss) Run.AddTokens(1, "miss");
    }

    private void Begin() => Run.BeginTurn();

    private void Grow(bool lurking) => LevelLayout.Spawn(Run, lurking, SpecialRate, SuperShare);

    private bool FinishOrGrow()
    {
        if (FinishLevel()) return true;
        Grow(Run.Imposter > 0);
        return false;
    }

    private void ApplyGod()
    {
        if (endlessHealth) Run.SetHp(ReelRules.HpMax);
        if (endlessTokens) Run.SetTokens(ReelRules.TokenCap);
    }

    private bool FinishLevel()
    {
        if (Run.Done.Count < Run.ReelCount) return false;
        LevelLayout.GoTo(Run, Run.Level + 1);
        Run.Heal(ReelRules.ClearHeal, "level_clear");
        return true;
    }

    private bool DieIfEmpty()
    {
        if (Run.Hp > 0) return false;
        Run.SetHp(0);
        if (Run.Tokens >= ReelRules.TokenCap) return false;
        Run.Restart();
        LevelLayout.GoTo(Run, 1);
        return true;
    }

    private JObject Info()
    {
        var o = new JObject
        {
            ["level"] = Run.Level, ["reel_count"] = Run.ReelCount, ["target"] = Run.Target,
            ["hp"] = Run.Hp, ["hp_max"] = ReelRules.HpMax, ["tokens"] = Run.Tokens, ["token_cap"] = ReelRules.TokenCap,
            ["gold"] = Run.Gold, ["shop_price"] = Run.ShopPrice, ["shop_rerolls"] = Run.ShopRerolls, ["bounce_reel"] = Run.BounceReel, ["poison"] = Run.Poison, ["rain"] = Run.Rain, ["haunted"] = Run.Haunted, ["imposter"] = Run.Imposter, ["betrayer"] = Run.Betrayer,
            ["debug"] = true,
            ["god"] = new JObject { ["hit"] = alwaysHit, ["bounce"] = alwaysBounce, ["health"] = endlessHealth, ["tokens"] = endlessTokens, ["special_rate"] = SpecialRate, ["super_chance"] = SuperShare },
        };
        if (Run.LastMiss >= 0) o["last_miss"] = Run.LastMiss;
        var done = new JObject();
        foreach (long reel in Run.Done) done[reel.ToString()] = true;
        o["done"] = done;
        o["cards"] = new JArray(Run.Cards);
        o["offers"] = new JArray(Run.Offers);
        o["card_slots"] = CardCatalog.Slots;
        var kinds = new JObject();
        foreach (var pair in Run.Kinds) kinds[pair.Key.ToString()] = pair.Value;
        if (Run.SpecialReel >= 0) kinds[Run.SpecialReel.ToString()] = Run.SpecialSuper ? "super" : "special";
        o["kinds"] = kinds;
        o["events"] = Run.Events;
        return o;
    }

    private static JObject Error(string message) => new JObject { ["error"] = message };
}
