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
    const int DebuffFrom = 3, BossEvery = 5, BossLateFrom = 15, BossEveryLate = 4, SpecialReach = 2;
    const double HostileShare = 0.40, HostileGrowth = 0.015, HostileShareMax = 0.60, HostileMax = 0.70, WinChance = 0.15, SpecialChance = 0.20, WinHeal = 0.10, ZombieShare = 0.10, ImposterChance = 0.30, ImposterGold = 0.20, ImposterDamage = 0.30;
    const int WinGold = 5, WinTokens = 3, ImposterTurns = 20;
    const int GoldRoll = 20, GoldPack = 15, GoldSkip = 10, GoldSurplus = 5, GoldDebuff = 5, GoldBoss = 20;
    const int HealSmall = 25, TokenBonus = 2, RainTurns = 10, SwordDamage = 20, PoisonTurns = 10, CleanseBounce = 1, CleanseSuper = 3, HauntedTurns = 10;
    const double SuperChance = 0.15, SpecialOnDebuff = 0.10, SkipTokenChance = 0.25, CompleteShare = 0.10, CompleteShareSuper = 0.20;
    const double ThiefShare = 0.10, SkullShare = 0.02, BossDamage = 0.30, HauntDebuff = 0.30, HauntBoss = 0.05, PoisonShare = 0.05;
    static readonly int[] RewardWeights = { 35, 25, 20, 15, 5 }, RewardWeightsSuper = { 30, 30, 25, 10, 5 };
    static readonly string[] Debuffs = { "sword", "coin_thief", "card_lock", "skull", "poison" };
    static readonly string[] Bosses = { "red_sword", "card_collector", "haunted", "zombie", "imposter" };
    static readonly string[] RewardKinds = { "gold", "pack", "heal", "tokens", "complete" };

    long level = 1, reelCount = 2, lastMiss = -1, bounceReel = -1;
    int target = Random.Range(0, 8), hp = HpMax, tokens, bagLeft, bagHits, gold, poison, rain, haunted, imposter;
    readonly HashSet<long> done = new HashSet<long>();
    readonly Dictionary<long, string> kinds = new Dictionary<long, string>();
    long specialReel = -1;
    bool specialSuper, specialImposter;

    // God mode switches, as in reel_debug
    bool alwaysHit, alwaysBounce, endlessHealth, endlessTokens;
    double? godSpecialRate, godSuperChance;     // sliders: override the Special drop chance / the Super share

    double SpecialDropRate => godSpecialRate ?? SpecialChance;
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
        if (first < reelCount && (spawn == "special" || spawn == "super" || spawn == "imposter" || spawn == "boss" || spawn == "debuff"))
        {
            if (specialReel == first) specialReel = -1;
            if (spawn == "boss" || spawn == "debuff") { kinds[first] = spawn; bounceReel = -1; }
            else
            {
                kinds.Remove(first);
                specialReel = first;
                specialSuper = spawn == "super";
                specialImposter = spawn == "imposter";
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
        var o = Info();
        o["session_id"] = "offline";
        return o;
    }

    public JObject Stop(long reel)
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
        bool correct;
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

        if (correct)
        {
            done.Add(reel);
            lastMiss = -1;
            bounceReel = -1;
            if (effect == null) AddTokens(1);
        }
        else
        {
            hp -= MissDamage;
            lastMiss = reel;
            if (Random.value < TokenOnMiss) AddTokens(1);
        }
        int cleansed = bounced && effect == null ? Cleanse(CleanseBounce) : 0;
        if (haunted > 0 && !(effect != null && (string)effect["effect"] == "haunted")) haunted--;   // counts down on every stop, not on the stop that caught it
        bool lurking = imposter > 0 && !(effect != null && (string)effect["effect"] == "imposter");
        if (lurking) imposter--;
        if (rain > 0) { rain--; AddTokens(1); }
        ApplyGod();
        bool dead = DieIfEmpty();

        bool clear = !dead && done.Count >= reelCount;
        if (clear) LevelUp();
        if (!dead && !clear)
        {
            RollBounce();
            MaybeSpecial(reel, lurking);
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

    public JObject Action(long reel, string action)
    {
        bool clear = false, dead = false;
        JObject info = null;
        string turned = null;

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
                info["super"] = super;
                UseSpecial();
                ApplyGod();
                dead = DieIfEmpty();      // an Imposter can kill
                if (!dead) clear = FinishLevel();
            }
            else
            {
                info = SpecialSkip();
                info["super"] = super;
                info["imposter"] = specialImposter;
                if (done.Add(reel) && lastMiss == reel) lastMiss = -1;   // the box stays a stopped Special, done like a rolled one
                if (bounceReel == reel) bounceReel = -1;
                UseSpecial();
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
                if (poison > 0)
                {
                    poison--;
                    if (gold > 0) gold -= (int)Math.Floor(gold * PoisonShare);
                }
                lastMiss = -1;
                turned = Haunt(reel);
            }
            else if (action == "skip")
            {
                if (hp > 0 && lastMiss != reel && !(kinds.TryGetValue(reel, out string k) && k == "debuff")) return Error("This reel was not missed");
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
        o["dead"] = dead;
        if (info != null) o["special"] = info;
        if (turned != null) o["haunted_turned"] = turned;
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
        int last = Math.Min(n - cut - more, imposter);
        imposter -= last;
        return cut + more + last;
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
        imposter = 0;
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
        lastMiss = -1;
        bounceReel = -1;
        BuildKinds(specialReel >= 0, specialSuper);
    }

    bool DieIfEmpty()
    {
        if (hp > 0) return false;
        hp = 0;
        if (tokens >= TokenCap) return false;
        LoseRun();
        return true;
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
    void MaybeSpecial(long stopped, bool lurking)
    {
        if (specialReel >= 0 || Random.value >= SpecialDropRate) return;
        bool fake = lurking && Random.value < ImposterChance;
        PlaceSpecial(!fake && Random.value < SuperShare, stopped, fake);
    }

    bool PlaceSpecial(bool super, long avoid = -1, bool fake = false)
    {
        long first = NextReel();
        var pool = new List<long>();
        bool onDebuff = Random.value < SpecialOnDebuff;      // a Special seldom lands on a Debuff box, never on a Boss box
        for (long i = Math.Max(0, first - SpecialReach); i <= Math.Min(reelCount - 1, first + SpecialReach); i++)
            if (i != bounceReel && i != avoid && (!kinds.TryGetValue(i, out string k) || k == "used_special" || k == "used_super" || k == "used_imposter" || (k == "debuff" && onDebuff))) pool.Add(i);   // never on the bouncing box
        if (pool.Count == 0) return false;
        specialReel = pool[Random.Range(0, pool.Count)];
        specialSuper = super;
        specialImposter = fake;
        return true;
    }

    int HostileRoom() => Math.Max(0, (int)Math.Floor(reelCount * HostileMax) - kinds.Values.Count(v => v == "boss" || v == "debuff"));

    // Debuff and Boss boxes are fixed for the level; a Special on hold moves to the new level
    void BuildKinds(bool held, bool heldSuper)
    {
        kinds.Clear();
        specialReel = -1;
        // every box whose number (1-based) is a multiple of the gap is a Boss; short levels may have none
        int gap = level >= BossLateFrom ? BossEveryLate : BossEvery;
        for (long i = 0; i < reelCount; i++) if ((i + 1) % gap == 0) kinds[i] = "boss";
        if (level >= DebuffFrom)
        {
            var pool = new List<long>();
            for (long i = 0; i < reelCount; i++) if (!kinds.ContainsKey(i)) pool.Add(i);
            double share = Math.Min(HostileShareMax, HostileShare + HostileGrowth * (level - DebuffFrom));
            int want = Math.Min((int)Math.Max(1, Math.Ceiling(reelCount * share) - reelCount / gap), HostileRoom());
            for (int k = 0; k < want && pool.Count > 0; k++)
            {
                int at = Random.Range(0, pool.Count);
                kinds[pool[at]] = "debuff";
                pool.RemoveAt(at);
            }
        }
        if (held) PlaceSpecial(heldSuper, -1, specialImposter);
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
        if (specialImposter)
        {
            int take = gold > 0 ? (int)Math.Floor(gold * ImposterGold) : 0;
            int bite = (int)Math.Ceiling(HpMax * ImposterDamage);
            gold -= take;
            hp -= bite;
            return new JObject { ["face"] = face, ["kind"] = "imposter", ["gold"] = -take, ["hp"] = -bite };
        }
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

    // a rolled or skipped Special has replaced its box for good
    void UseSpecial()
    {
        kinds[specialReel] = specialImposter ? "used_imposter" : specialSuper ? "used_super" : "used_special";
        specialReel = -1;
    }

    // Haunted: a rerolled box may turn into a Boss or Debuff box
    string Haunt(long reel)
    {
        if (haunted <= 0 || kinds.ContainsKey(reel) || specialReel == reel || HostileRoom() <= 0) return null;
        double r = Random.value;
        string kind = r < HauntBoss ? "boss" : r < HauntBoss + HauntDebuff ? "debuff" : null;
        if (kind != null) kinds[reel] = kind;
        return kind;
    }

    JObject SpecialSkip()
    {
        int mult = specialSuper ? 2 : 1;
        var info = new JObject { ["gold"] = GoldSkip * mult, ["tokens"] = 0 };
        gold += GoldSkip * mult;
        if (Random.value < SkipTokenChance) { info["tokens"] = mult; AddTokens(mult); }
        return info;
    }

    int Infect(double share)
    {
        long first = NextReel();
        var pool = new List<long>();
        for (long i = first + 1; i < reelCount; i++)
            if (!done.Contains(i) && !kinds.ContainsKey(i) && specialReel != i) pool.Add(i);
        int want = Math.Min((int)Math.Ceiling((reelCount - first - 1) * share), HostileRoom()), turned = 0;
        for (int n = 0; n < want && pool.Count > 0; n++)
        {
            int at = Random.Range(0, pool.Count);
            kinds[pool[at]] = "debuff";
            pool.RemoveAt(at);
            turned++;
        }
        return turned;
    }

    // 8 faces: the effects first, then the winning symbols
    JObject ApplyEffect(string kind)
    {
        var list = kind == "boss" ? Bosses : Debuffs;
        int face = Random.value < WinChance ? Random.Range(5, 8) : Random.Range(0, 5);
        string name = face < list.Length ? list[face] : "win";
        var info = new JObject { ["face"] = face, ["effect"] = name };
        int pay = kind == "boss" ? GoldBoss : GoldDebuff;
        switch (name)
        {
            case "win":
                pay *= WinGold;
                int heal = Math.Min(HpMax - hp, (int)Math.Ceiling(HpMax * WinHeal));
                hp += heal;
                AddTokens(WinTokens);
                info["hp"] = heal;
                info["tokens"] = WinTokens;
                break;
            case "sword": hp -= SwordDamage; info["hp"] = -SwordDamage; break;
            case "coin_thief":
                int take = gold > 0 ? (int)Math.Floor(gold * ThiefShare) : 0;
                gold -= take;
                info["gold"] = -take;
                break;
            case "skull": info["boxes"] = Infect(SkullShare); break;
            case "zombie": info["boxes"] = Infect(ZombieShare); break;
            case "poison": poison = PoisonTurns; info["turns"] = PoisonTurns; break;
            case "red_sword":
            case "card_collector":   // shortcut: no cards yet, so it hits like Red Sword
                int dmg = (int)Math.Ceiling(HpMax * BossDamage);
                hp -= dmg;
                info["hp"] = -dmg;
                break;
            case "haunted": haunted = HauntedTurns; info["turns"] = HauntedTurns; break;
            case "imposter": imposter = ImposterTurns; info["turns"] = ImposterTurns; break;
        }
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
            ["gold"] = gold, ["bounce_reel"] = bounceReel, ["poison"] = poison, ["rain"] = rain, ["haunted"] = haunted, ["imposter"] = imposter,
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
