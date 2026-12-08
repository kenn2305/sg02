using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

// Stand-in for the Lua scripts so the prototype runs without logging in.
// Mirrors reel_config, reel_start, reel_stop, reel_action and reel_set_level; keep them in step.
// Progress lives only until Play Mode ends.
public class LocalReelServer
{
    // same values as reel_config.settings()
    const int HpMax = 100, MissDamage = 5, ClearHeal = 30, SkipHeal = 50, TokenCap = 8, Bag = 8, BagHits = 2;
    const double TokenOnMiss = 0.25, BounceChance = 0.10;
    const long MaxLevel = 4503599627370495;
    const int DebuffFrom = 3, BossEvery = 5, SpecialReach = 2;
    const double DebuffShare = 0.14, SpecialStart = 0.20, SpecialStep = 0.01, SpecialFloor = 0.01;
    const int GoldRoll = 20, GoldPack = 15, GoldSkip = 10, GoldSurplus = 5, GoldDebuff = 5, GoldBoss = 20;
    const int HealSmall = 25, TokenBonus = 2, RainTurns = 10, SwordDamage = 20, PoisonTurns = 10, PoisonCost = 2, CleanseBounce = 1, CleanseSuper = 3, HauntedTurns = 10;
    const double SuperChance = 0.05, SpecialOnDebuff = 0.10, SkipTokenChance = 0.25, CompleteShare = 0.10, CompleteShareSuper = 0.20;
    const double ThiefShare = 0.10, SkullShare = 0.02, BossDamage = 0.30, HauntChance = 0.30;
    static readonly int[] RewardWeights = { 35, 25, 20, 15, 5 }, RewardWeightsSuper = { 30, 30, 25, 10, 5 };
    static readonly string[] Debuffs = { "sword", "coin_thief", "card_lock", "skull", "poison" };
    static readonly string[] Bosses = { "red_sword", "card_collector", "haunted" };
    static readonly string[] RewardKinds = { "gold", "pack", "heal", "tokens", "complete" };

    long level = 1, reelCount = 2, lastMiss = -1, bounceReel = -1;
    int target = Random.Range(0, 8), hp = HpMax, tokens, bagLeft, bagHits, gold, poison, rain, haunted;
    readonly HashSet<long> done = new HashSet<long>(), hauntDone = new HashSet<long>();
    readonly Dictionary<long, string> kinds = new Dictionary<long, string>();
    long specialReel = -1;
    bool specialSuper;
    double specialRate = SpecialStart;

    // God mode switches, as in reel_debug
    bool alwaysHit, alwaysBounce, endlessHealth, endlessTokens;
    double? godSpecialRate, godSuperChance;     // sliders: override the Special drop chance / the Super share

    double SpecialDropRate => godSpecialRate ?? Math.Max(SpecialFloor, specialRate);
    double SuperShare => godSuperChance ?? SuperChance;

    public LocalReelServer() => BuildKinds(false, false);

    public JObject Debug(JObject p)
    {
        if (p["always_hit"] != null) alwaysHit = (bool)p["always_hit"];
        if (p["always_bounce"] != null) alwaysBounce = (bool)p["always_bounce"];
        if (p["endless_health"] != null) endlessHealth = (bool)p["endless_health"];
        if (p["endless_tokens"] != null) endlessTokens = (bool)p["endless_tokens"];
        if (p["hp"] != null) hp = Math.Max(0, Math.Min(HpMax, (int)p["hp"]));
        if (p["tokens"] != null) tokens = Math.Max(0, Math.Min(TokenCap, (int)p["tokens"]));
        if (p["gold"] != null) gold = (int)p["gold"];
        if (p["special_rate"] != null) godSpecialRate = Math.Max(0, Math.Min(1, (double)p["special_rate"]));
        if (p["super_chance"] != null) godSuperChance = Math.Max(0, Math.Min(1, (double)p["super_chance"]));
        long first = NextReel();
        string spawn = (string)p["spawn"];
        if (first < reelCount && (spawn == "special" || spawn == "super" || spawn == "boss" || spawn == "debuff"))
        {
            if (specialReel == first) specialReel = -1;
            if (spawn == "boss" || spawn == "debuff") { kinds[first] = spawn; bounceReel = -1; }
            else
            {
                kinds.Remove(first);
                specialReel = first;
                specialSuper = spawn == "super";
                bounceReel = -1;      // Special boxes never bounce
            }
        }
        ApplyGod();
        RollBounce();
        return Info();
    }

    void ApplyGod()
    {
        if (endlessHealth) hp = HpMax;
        if (endlessTokens) tokens = TokenCap;
    }

    public JObject Start()
    {
        if (hp > 0) lastMiss = -1;
        var o = Info();
        o["session_id"] = "offline";
        return o;
    }

    public JObject Stop(long reel, double _)
    {
        if (reel < 0 || reel >= reelCount) return Error("Invalid reel");
        if (done.Contains(reel)) return Error("This reel is already correct");
        if (reel != NextReel()) return Error("Solve the earlier reels first");
        if (hp <= 0) return Error("Out of health: use the token bar");
        if (lastMiss == reel) return Error("Reroll this reel first");
        if (specialReel == reel) return Error("Roll or skip the Special box with reel_action");

        kinds.TryGetValue(reel, out string kind);
        bool bounced = bounceReel == reel;
        int symbol;
        bool correct, ghost = false;
        JObject effect = null;

        if (kind == "debuff" || kind == "boss")
        {
            effect = ApplyEffect(kind);
            symbol = (int)effect["face"];
            correct = true;
        }
        else
        {
            symbol = bounced || alwaysHit || Lucky() ? target : (target + Random.Range(1, 8)) % 8;
            correct = symbol == target;
        }

        // Haunted: a Boss or Debuff box may have to be rolled once more (once per box); the miss costs no health
        if (effect != null && (string)effect["effect"] != "haunted" && haunted > 0 && !hauntDone.Contains(reel) && Random.value < HauntChance)
        {
            hauntDone.Add(reel);
            correct = false;
            ghost = true;
        }

        if (correct)
        {
            done.Add(reel);
            lastMiss = -1;
            bounceReel = -1;
            if (effect == null) AddTokens(1);
        }
        else if (ghost) lastMiss = reel;
        else
        {
            hp -= MissDamage;
            lastMiss = reel;
            if (Random.value < TokenOnMiss) AddTokens(1);
        }
        int cleansed = bounced && effect == null ? Cleanse(CleanseBounce) : 0;
        if (haunted > 0 && !(effect != null && (string)effect["effect"] == "haunted")) haunted--;   // counts down on every stop, not on the stop that caught it
        if (rain > 0) { rain--; AddTokens(1); }
        ApplyGod();

        bool dead = false;
        if (hp <= 0)
        {
            hp = 0;
            if (tokens < TokenCap) { dead = true; LoseRun(); }
        }

        bool clear = !dead && done.Count >= reelCount;
        if (clear) LevelUp();
        if (!dead && !clear)
        {
            RollBounce();
            MaybeSpecial(reel);
        }

        var o = Info();
        o["symbol"] = symbol;
        o["hit"] = bounced;
        o["cleansed"] = cleansed;
        o["correct"] = correct;
        o["haunted_roll"] = ghost;
        if (effect != null) o["effect"] = effect;
        o["kind"] = kind;
        o["level_clear"] = clear;
        o["dead"] = dead;
        return o;
    }

    public JObject Action(long reel, string action)
    {
        bool clear = false;
        JObject info = null;

        if (action == "special_roll" || action == "special_skip")
        {
            if (specialReel < 0 || specialReel != reel) return Error("No Special box here");
            if (hp <= 0) return Error("Out of health: use the token bar");
            bool super = specialSuper;
            if (action == "special_roll")
            {
                info = SpecialRoll();
                info["cleansed"] = super ? Cleanse(CleanseSuper) : 0;
                if (done.Add(reel) && lastMiss == reel) lastMiss = -1;
                if (bounceReel == reel) bounceReel = -1;
                specialRate = Math.Max(SpecialFloor, specialRate - SpecialStep);
                info["super"] = super;
                specialReel = -1;
                ApplyGod();
                clear = FinishLevel();
            }
            else
            {
                info = SpecialSkip();
                info["super"] = super;
                if (done.Add(reel) && lastMiss == reel) lastMiss = -1;   // the box stays a stopped Special, done like a rolled one
                if (bounceReel == reel) bounceReel = -1;
                specialReel = -1;
                ApplyGod();
                clear = FinishLevel();
            }
        }
        else
        {
            if (reel != NextReel() || reel >= reelCount) return Error("Invalid reel");
            if (action == "reroll")
            {
                if (lastMiss != reel) return Error("This reel was not missed");
                if (hp <= 0) return Error("Out of health: use the token bar");
                if (poison > 0) { poison--; gold -= PoisonCost; }
                lastMiss = -1;
            }
            else if (action == "skip")
            {
                if (lastMiss != reel && !(kinds.TryGetValue(reel, out string k) && k == "debuff")) return Error("This reel was not missed");
                if (tokens < TokenCap) return Error("The token bar is not full");
                tokens = 0;
                hp = Math.Min(HpMax, hp + SkipHeal);
                done.Add(reel);
                lastMiss = -1;
                bounceReel = -1;
                ApplyGod();
                clear = FinishLevel();
            }
            else return Error("Unknown action");
        }

        var o = Info();
        o["action"] = action;
        o["level_clear"] = clear;
        if (info != null) o["special"] = info;
        return o;
    }

    public JObject SetLevel(long value)
    {
        if (value < 1 || value > MaxLevel) return Error("level is out of range");
        specialReel = -1;
        GoTo(value);
        if (hp <= 0) hp = HpMax;
        return Info();
    }

    // ---------------------------------------------------------------- rules

    long NextReel()
    {
        long next = 0;
        while (done.Contains(next)) next++;
        return next;
    }

    bool FinishLevel()
    {
        bool clear = done.Count >= reelCount;
        if (clear) LevelUp();
        return clear;
    }

    // takes up to n stops off the running Poison, then Haunted; returns how many went
    int Cleanse(int n)
    {
        int cut = Math.Min(n, poison);
        poison -= cut;
        int more = Math.Min(n - cut, haunted);
        haunted -= more;
        return cut + more;
    }

    void LevelUp()
    {
        GoTo(level + 1);
        hp = Math.Min(HpMax, hp + ClearHeal);
    }

    void LoseRun()
    {
        hp = HpMax; tokens = 0; gold = 0; poison = 0; rain = 0; haunted = 0;
        specialReel = -1;
        specialRate = SpecialStart;
        GoTo(1);
    }

    // boxes in a level: 2 per level up to level 5, then it grows slowly (same formula as reels_for in reel_config.lua)
    static long ReelsFor(long value) => value <= 5 ? 2 * value : 10 + (long)Math.Floor(4 * Math.Log(value / 5.0, 2) + 0.5);

    void GoTo(long value)
    {
        level = value;
        reelCount = ReelsFor(value);
        target = (target + Random.Range(1, 8)) % 8;
        done.Clear();
        hauntDone.Clear();
        lastMiss = -1;
        bounceReel = -1;
        BuildKinds(specialReel >= 0, specialSuper);
    }

    void AddTokens(int n)
    {
        int used = Math.Min(TokenCap - tokens, n);
        tokens += used;
        gold += (n - used) * GoldSurplus;
    }

    // the box in play bounces until it is rolled: its roll always hits
    void RollBounce()
    {
        long first = NextReel();
        if (bounceReel != first) bounceReel = -1;
        bool noBounce = specialReel == first || (kinds.TryGetValue(first, out string kind) && (kind == "boss" || kind == "debuff"));
        if (noBounce) { bounceReel = -1; return; }   // Boss, Debuff and Special boxes never bounce
        if (first < reelCount && bounceReel < 0 && (alwaysBounce || Random.value < BounceChance)) bounceReel = first;
    }

    // `stopped` is the box that was just stopped: a Special never drops on it
    void MaybeSpecial(long stopped)
    {
        if (specialReel >= 0 || Random.value >= SpecialDropRate) return;
        PlaceSpecial(Random.value < SuperShare, stopped);
    }

    bool PlaceSpecial(bool super, long avoid = -1)
    {
        long first = NextReel();
        var pool = new List<long>();
        bool onDebuff = Random.value < SpecialOnDebuff;      // a Special seldom lands on a Debuff box, never on a Boss box
        for (long i = Math.Max(0, first - SpecialReach); i <= Math.Min(reelCount - 1, first + SpecialReach); i++)
            if (i != bounceReel && i != avoid && (!kinds.TryGetValue(i, out string k) || (k == "debuff" && onDebuff))) pool.Add(i);   // never on the bouncing box
        if (pool.Count == 0) return false;
        specialReel = pool[Random.Range(0, pool.Count)];
        specialSuper = super;
        return true;
    }

    // Debuff and Boss boxes are fixed for the level; a Special on hold moves to the new level
    void BuildKinds(bool held, bool heldSuper)
    {
        kinds.Clear();
        specialReel = -1;
        // every box whose number (1-based) is a multiple of BossEvery is a Boss; short levels may have none
        for (long i = 0; i < reelCount; i++) if ((i + 1) % BossEvery == 0) kinds[i] = "boss";
        if (level >= DebuffFrom)
        {
            var pool = new List<long>();
            for (long i = 0; i < reelCount; i++) if (!kinds.ContainsKey(i)) pool.Add(i);
            int want = (int)Math.Max(1, Math.Ceiling(reelCount * DebuffShare));
            for (int k = 0; k < want && pool.Count > 0; k++)
            {
                int at = Random.Range(0, pool.Count);
                kinds[pool[at]] = "debuff";
                pool.RemoveAt(at);
            }
        }
        if (held) PlaceSpecial(heldSuper);
    }

    // solves random unfinished boxes at once (any kind, never the Special being rolled)
    JArray GiveBoxes(int want)
    {
        var pool = new List<long>();
        for (long i = 0; i < reelCount; i++) if (!done.Contains(i) && i != specialReel) pool.Add(i);
        var picked = new List<long>();
        for (int n = 0; n < want && pool.Count > 0; n++)
        {
            int at = Random.Range(0, pool.Count);
            picked.Add(pool[at]);
            pool.RemoveAt(at);
        }
        picked.Sort();
        var solved = new JArray();
        foreach (long i in picked)
        {
            done.Add(i);
            if (lastMiss == i) lastMiss = -1;
            if (bounceReel == i) bounceReel = -1;
            var box = new JObject { ["box"] = i + 1 };
            if (kinds.TryGetValue(i, out string kind)) box["kind"] = kind;
            solved.Add(box);
        }
        return solved;
    }

    static int Pick(int[] weights)
    {
        int r = Random.Range(1, weights.Sum() + 1);
        for (int i = 0; i < weights.Length; i++)
        {
            r -= weights[i];
            if (r <= 0) return i;
        }
        return weights.Length - 1;
    }

    JObject SpecialRoll()
    {
        int face = Pick(specialSuper ? RewardWeightsSuper : RewardWeights);
        int mult = specialSuper ? 2 : 1;
        var info = new JObject { ["face"] = face, ["kind"] = RewardKinds[face] };
        int pay = 0;
        switch (face)
        {
            case 0: pay = GoldRoll * mult; break;
            case 1: pay = GoldPack * mult; break;   // shortcut: a pack pays gold until cards exist
            case 2:
                int before = hp;
                hp = specialSuper ? HpMax : Math.Min(HpMax, hp + HealSmall);
                info["hp"] = hp - before;
                break;
            case 3:
                if (specialSuper) { rain = RainTurns; info["turns"] = RainTurns; }
                else { AddTokens(TokenBonus); info["tokens"] = TokenBonus; }
                break;
            default:
                info["solved"] = GiveBoxes((int)Math.Ceiling(reelCount * (specialSuper ? CompleteShareSuper : CompleteShare)));
                break;
        }
        if (pay != 0) { gold += pay; info["gold"] = pay; }
        return info;
    }

    JObject SpecialSkip()
    {
        int mult = specialSuper ? 2 : 1;
        var info = new JObject { ["gold"] = GoldSkip * mult, ["tokens"] = 0 };
        gold += GoldSkip * mult;
        if (Random.value < SkipTokenChance) { info["tokens"] = mult; AddTokens(mult); }
        return info;
    }

    int Skull()
    {
        long first = NextReel();
        var pool = new List<long>();
        for (long i = first + 1; i < reelCount; i++)
            if (!done.Contains(i) && !kinds.ContainsKey(i) && specialReel != i) pool.Add(i);
        int want = (int)Math.Ceiling((reelCount - first - 1) * SkullShare), turned = 0;
        for (int n = 0; n < want && pool.Count > 0; n++)
        {
            int at = Random.Range(0, pool.Count);
            kinds[pool[at]] = "debuff";
            pool.RemoveAt(at);
            turned++;
        }
        return turned;
    }

    JObject ApplyEffect(string kind)
    {
        var list = kind == "boss" ? Bosses : Debuffs;
        int face = Random.Range(0, list.Length);
        string name = list[face];
        var info = new JObject { ["face"] = face, ["effect"] = name };
        switch (name)
        {
            case "sword": hp -= SwordDamage; info["hp"] = -SwordDamage; break;
            case "coin_thief":
                int take = gold > 0 ? (int)Math.Floor(gold * ThiefShare) : 0;
                gold -= take;
                info["gold"] = -take;
                break;
            case "skull": info["boxes"] = Skull(); break;
            case "poison": poison = PoisonTurns; info["turns"] = PoisonTurns; break;
            case "red_sword":
            case "card_collector":   // shortcut: no cards yet, so it hits like Red Sword
                int dmg = (int)Math.Ceiling(HpMax * BossDamage);
                hp -= dmg;
                info["hp"] = -dmg;
                break;
            case "haunted": haunted = HauntedTurns; info["turns"] = HauntedTurns; break;
        }
        int pay = kind == "boss" ? GoldBoss : GoldDebuff;
        gold += pay;
        info["paid"] = pay;
        return info;
    }

    // draw without putting back: every bag holds exactly BagHits wins
    bool Lucky()
    {
        if (bagLeft <= 0) { bagLeft = Bag; bagHits = BagHits; }
        bool win = Random.Range(0, bagLeft) < bagHits;
        bagLeft--;
        if (win) bagHits--;
        return win;
    }

    JObject Info()
    {
        var o = new JObject
        {
            ["level"] = level, ["reel_count"] = reelCount, ["target"] = target,
            ["hp"] = hp, ["hp_max"] = HpMax, ["tokens"] = tokens, ["token_cap"] = TokenCap,
            ["gold"] = gold, ["bounce_reel"] = bounceReel, ["poison"] = poison, ["rain"] = rain, ["haunted"] = haunted,
            ["debug"] = true,
            ["god"] = new JObject { ["hit"] = alwaysHit, ["bounce"] = alwaysBounce, ["health"] = endlessHealth, ["tokens"] = endlessTokens, ["special_rate"] = SpecialDropRate, ["super_chance"] = SuperShare },
        };
        if (lastMiss >= 0) o["last_miss"] = lastMiss;
        var map = new JObject();
        foreach (long reel in done) map[reel.ToString()] = true;
        o["done"] = map;
        var kindMap = new JObject();
        foreach (var pair in kinds) kindMap[pair.Key.ToString()] = pair.Value;
        if (specialReel >= 0) kindMap[specialReel.ToString()] = specialSuper ? "super" : "special";
        o["kinds"] = kindMap;
        return o;
    }

    static JObject Error(string message) => new JObject { ["error"] = message };
}
