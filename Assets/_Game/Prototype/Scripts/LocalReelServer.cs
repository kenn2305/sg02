using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

// Stand-in for the Lua scripts so the prototype runs without logging in.
// Mirrors the rules of reel_start, reel_stop and reel_set_level; keep them in step.
// Progress lives only until Play Mode ends.
public class LocalReelServer
{
    const double Multiple = 7.0, Window = 1.0;
    const long MaxLevel = 4503599627370495;

    long level = 1, reelCount = 2;
    int target = Random.Range(0, 8);
    readonly HashSet<long> done = new HashSet<long>();

    public JObject Start()
    {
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
        long next = 0;
        while (done.Contains(next)) next++;
        if (reel != next) return Error("Solve the earlier reels first");

        bool hit = elapsed >= Multiple && elapsed % Multiple < Window;
        int symbol = hit ? target : Random.Range(0, 8);
        bool correct = symbol == target;
        if (correct) done.Add(reel);

        bool clear = done.Count >= reelCount;
        if (clear) GoTo(level + 1);

        var o = Info();
        o["symbol"] = symbol;
        o["correct"] = correct;
        o["level_clear"] = clear;
        return o;
    }

    public JObject SetLevel(long value)
    {
        if (value < 1 || value > MaxLevel) return Error("level is out of range");
        GoTo(value);
        return Info();
    }

    void GoTo(long value)
    {
        level = value;
        reelCount = 2 * value;
        target = (target + Random.Range(1, 8)) % 8;
        done.Clear();
    }

    JObject Info() => new JObject { ["level"] = level, ["reel_count"] = reelCount, ["target"] = target };

    static JObject Error(string message) => new JObject { ["error"] = message };
}
