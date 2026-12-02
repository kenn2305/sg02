using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

// Stand-in for the Lua scripts so the prototype runs without logging in.
// Mirrors reel_config, reel_start, reel_stop, reel_action and reel_set_level; keep them in step.
// Progress lives only until Play Mode ends.
public class LocalReelServer
{
    // same values as reel_config.settings()
    const int HpMax = 100, MissDamage = 5, ClearHeal = 30, SkipHeal = 50, TokenCap = 8, Bag = 8, BagHits = 2;
    const double TokenOnMiss = 0.25, CueChance = 0.15, CueMin = 1.2, CueMax = 4.5, CueWindow = 0.3, CueGrace = 0.2;
    const long MaxLevel = 4503599627370495;

    long level = 1, reelCount = 2, lastMiss = -1;
    int target = Random.Range(0, 8), hp = HpMax, tokens, bagLeft, bagHits;
    double cueAt;
    readonly HashSet<long> done = new HashSet<long>();

    // God mode switches, as in reel_debug
    bool alwaysHit, alwaysCue, endlessHealth, endlessTokens;

    public LocalReelServer() => NewCue();

    public JObject Debug(JObject p)
    {
        if (p["always_hit"] != null) alwaysHit = (bool)p["always_hit"];
        if (p["always_cue"] != null) alwaysCue = (bool)p["always_cue"];
        if (p["endless_health"] != null) endlessHealth = (bool)p["endless_health"];
        if (p["endless_tokens"] != null) endlessTokens = (bool)p["endless_tokens"];
        if (p["hp"] != null) hp = System.Math.Max(0, System.Math.Min(HpMax, (int)p["hp"]));
        if (p["tokens"] != null) tokens = System.Math.Max(0, System.Math.Min(TokenCap, (int)p["tokens"]));
        ApplyGod();
        NewCue();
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
        NewCue();
        var map = new JObject();
        foreach (long reel in done) map[reel.ToString()] = true;
        var o = Info();
        o["session_id"] = "offline";
        o["done"] = map;
        return o;
    }

    public JObject Stop(long reel, double elapsed)
    {
        if (reel < 0 || reel >= reelCount) return Error("Invalid reel");
        if (done.Contains(reel)) return Error("This reel is already correct");
        if (reel != NextReel()) return Error("Solve the earlier reels first");
        if (hp <= 0) return Error("Out of health: use the token bar");
        if (lastMiss == reel) return Error("Reroll this reel first");

        bool hit = alwaysHit || (cueAt >= 0 && elapsed >= cueAt && elapsed <= cueAt + CueWindow + CueGrace);
        int symbol = hit || Lucky() ? target : (target + Random.Range(1, 8)) % 8;
        bool correct = symbol == target;

        if (correct)
        {
            done.Add(reel);
            lastMiss = -1;
            tokens = System.Math.Min(TokenCap, tokens + 1);
        }
        else
        {
            hp -= MissDamage;
            lastMiss = reel;
            if (Random.value < TokenOnMiss) tokens = System.Math.Min(TokenCap, tokens + 1);
        }

        bool dead = false;
        if (hp <= 0)
        {
            hp = 0;
            if (tokens < TokenCap)
            {
                dead = true;
                hp = HpMax;
                tokens = 0;
                GoTo(1);
            }
        }

        ApplyGod();

        bool clear = !dead && done.Count >= reelCount;
        if (clear) LevelUp();
        NewCue();

        var o = Info();
        o["symbol"] = symbol;
        o["hit"] = hit;
        o["correct"] = correct;
        o["level_clear"] = clear;
        o["dead"] = dead;
        return o;
    }

    public JObject Action(long reel, string action)
    {
        if (reel != NextReel() || reel >= reelCount) return Error("Invalid reel");
        if (action != "ready" && lastMiss != reel) return Error("This reel was not missed");

        bool clear = false;
        if (action == "ready")
        {
            if (hp <= 0) return Error("Out of health: use the token bar");
        }
        else if (action == "reroll")
        {
            if (hp <= 0) return Error("Out of health: use the token bar");
        }
        else if (action == "skip")
        {
            if (tokens < TokenCap) return Error("The token bar is not full");
            tokens = 0;
            hp = System.Math.Min(HpMax, hp + SkipHeal);
            done.Add(reel);
            clear = done.Count >= reelCount;
            if (clear) LevelUp();
            ApplyGod();
        }
        else return Error("Unknown action");

        if (action != "ready") lastMiss = -1;
        NewCue();
        var o = Info();
        o["action"] = action;
        o["level_clear"] = clear;
        return o;
    }

    public JObject SetLevel(long value)
    {
        if (value < 1 || value > MaxLevel) return Error("level is out of range");
        GoTo(value);
        if (hp <= 0) hp = HpMax;
        NewCue();
        return Info();
    }

    long NextReel()
    {
        long next = 0;
        while (done.Contains(next)) next++;
        return next;
    }

    void LevelUp()
    {
        GoTo(level + 1);
        hp = System.Math.Min(HpMax, hp + ClearHeal);
    }

    // most tries get no shake at all
    void NewCue() => cueAt = alwaysCue || Random.value < CueChance ? CueMin + Random.value * (CueMax - CueMin) : -1;

    // draw without putting back: every bag holds exactly BagHits wins
    bool Lucky()
    {
        if (bagLeft <= 0) { bagLeft = Bag; bagHits = BagHits; }
        bool win = Random.Range(0, bagLeft) < bagHits;
        bagLeft--;
        if (win) bagHits--;
        return win;
    }

    void GoTo(long value)
    {
        level = value;
        reelCount = 2 * value;
        target = (target + Random.Range(1, 8)) % 8;
        done.Clear();
        lastMiss = -1;
    }

    JObject Info()
    {
        var o = new JObject
        {
            ["level"] = level, ["reel_count"] = reelCount, ["target"] = target,
            ["hp"] = hp, ["hp_max"] = HpMax, ["tokens"] = tokens, ["token_cap"] = TokenCap,
            ["cue_at"] = cueAt, ["cue_window"] = CueWindow, ["debug"] = true,
            ["god"] = new JObject { ["hit"] = alwaysHit, ["cue"] = alwaysCue, ["health"] = endlessHealth, ["tokens"] = endlessTokens },
        };
        if (lastMiss >= 0) o["last_miss"] = lastMiss;
        return o;
    }

    static JObject Error(string message) => new JObject { ["error"] = message };
}
