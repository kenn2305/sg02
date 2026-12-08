using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

// The offline server is a copy of the Lua rules: these fail when the two drift apart.
public class ReelRulesTests
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Static;

    static string Settings()
    {
        string lua = File.ReadAllText("Assets/SaiGame/LuaScript/Scripts/reel_config.lua");
        int from = lua.IndexOf("function settings()", StringComparison.Ordinal);
        return Regex.Replace(lua.Substring(from, lua.IndexOf("function rand(", StringComparison.Ordinal) - from), "--.*", "");
    }

    static object Value(string name) =>
        typeof(LocalReelServer).GetField(string.Concat(name.Split('_').Select(w => char.ToUpper(w[0]) + w.Substring(1))), Private)?.GetValue(null);

    [Test]
    public void OfflineNumbersMatchTheLuaSettings()
    {
        var numbers = Regex.Matches(Settings(), @"(\w+)\s*=\s*([0-9.]+)\s*[,\r\n]").Cast<Match>().ToList();
        Assert.Greater(numbers.Count, 30);
        foreach (var m in numbers)
        {
            string name = m.Groups[1].Value;
            Assert.IsNotNull(Value(name), name + " has no copy in LocalReelServer");
            Assert.AreEqual(double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                            Convert.ToDouble(Value(name)), 1e-9, name);
        }
        foreach (Match m in Regex.Matches(Settings(), @"(reward_weights\w*)\s*=\s*\{([^}]*)\}"))
            CollectionAssert.AreEqual(m.Groups[2].Value.Split(',').Select(s => int.Parse(s.Trim())), (int[])Value(m.Groups[1].Value), m.Groups[1].Value);
    }

    [Test]
    public void FreeSolveNeverPicksTheRolledBoxOrADoneOne()
    {
        int rolls = 0;
        for (int n = 0; n < 2000; n++)
        {
            var server = new LocalReelServer();
            server.SetLevel(10);
            server.Debug(new JObject { ["spawn"] = "super" });
            var result = server.Action(0, "special_roll");
            if ((string)result["special"]["kind"] != "complete") continue;
            rolls++;
            var solved = (JArray)result["special"]["solved"];
            Assert.AreEqual(3, solved.Count);          // 20% of 14 boxes, rounded up
            Assert.IsFalse(solved.Any(b => (long)b["box"] == 1), "the rolled box solved itself");
            Assert.AreEqual(4, ((JObject)result["done"]).Count);
        }
        Assert.Greater(rolls, 0);
    }

    [Test]
    public void ReopeningTheGameKeepsAMissedBox()
    {
        var server = new LocalReelServer();
        for (int n = 0; n < 200; n++)
        {
            server.SetLevel(2);
            server.Debug(new JObject { ["hp"] = 100 });
            var stop = server.Stop(0);
            if (stop["error"] != null || (bool)stop["correct"]) continue;
            Assert.AreEqual(0, (long)server.Start()["last_miss"]);
            return;
        }
        Assert.Fail("no miss in 200 stops");
    }

    static void Set(LocalReelServer s, string field, object value) =>
        typeof(LocalReelServer).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(s, value);

    [Test]
    public void ASpecialOnADebuffBoxReplacesItForGood()
    {
        foreach (string action in new[] { "special_roll", "special_skip" })
        {
            var server = new LocalReelServer();
            server.SetLevel(3);
            server.Debug(new JObject { ["spawn"] = "debuff" });
            Set(server, "specialReel", 0L);
            Assert.AreEqual("used_special", (string)server.Action(0, action)["kinds"]["0"], action);
        }
    }

    // misses box 1, then rerolls it with the given effects running; returns the answer to the reroll
    static JObject Reroll(int poison, int haunted)
    {
        while (true)
        {
            var server = new LocalReelServer();
            server.SetLevel(2);
            if ((bool)server.Stop(0)["correct"]) continue;
            Set(server, "poison", poison);
            Set(server, "haunted", haunted);
            server.Debug(new JObject { ["gold"] = 87 });
            return server.Action(0, "reroll");
        }
    }

    [Test]
    public void PoisonTakesATwentiethOfTheGoldOnAReroll() => Assert.AreEqual(83, (int)Reroll(10, 0)["gold"]);

    [Test]
    public void HauntedTurnsSomeRerolledBoxes()
    {
        int mini = 0, boss = 0;
        for (int n = 0; n < 4000; n++)
        {
            var o = Reroll(0, 10);
            var kind = (string)o["haunted_turned"];
            Assert.AreEqual(kind, (string)o["kinds"]["0"]);
            if (kind == "debuff") mini++; else if (kind == "boss") boss++;
        }
        Assert.AreEqual(0.30, mini / 4000.0, 0.04);
        Assert.AreEqual(0.05, boss / 4000.0, 0.02);
    }

    [Test]
    public void TheJackpotIsRareOnBossAndMiniBossDrums()
    {
        foreach (string kind in new[] { "boss", "debuff" })
        {
            var seen = new System.Collections.Generic.Dictionary<string, int>();
            for (int n = 0; n < 8000; n++)
            {
                var server = new LocalReelServer();
                server.SetLevel(10);
                server.Debug(new JObject { ["spawn"] = kind });
                string effect = (string)server.Stop(0)["effect"]["effect"];
                seen[effect] = seen.TryGetValue(effect, out int c) ? c + 1 : 1;
            }
            Assert.AreEqual(6, seen.Count, kind);
            foreach (var pair in seen)
                Assert.AreEqual(pair.Key == "win" ? 1200 : 1360, pair.Value, 140, kind + " " + pair.Key);   // 15% and 17% each
        }
    }

    static LocalReelServer WithImposter(int hp, int tokens)
    {
        var server = new LocalReelServer();
        server.SetLevel(2);
        server.Debug(new JObject { ["gold"] = 100, ["hp"] = hp, ["tokens"] = tokens, ["spawn"] = "imposter" });
        return server;
    }

    [Test]
    public void ARolledImposterBitesAndASkippedOnePays()
    {
        var rolled = WithImposter(100, 0).Action(0, "special_roll");
        Assert.AreEqual(80, (int)rolled["gold"]);
        Assert.AreEqual(70, (int)rolled["hp"]);
        Assert.AreEqual("used_imposter", (string)rolled["kinds"]["0"]);
        var skipped = WithImposter(100, 0).Action(0, "special_skip");
        Assert.AreEqual(110, (int)skipped["gold"]);
        Assert.AreEqual(100, (int)skipped["hp"]);
    }

    [Test]
    public void BoxCountsSplitsTheLevelByKind()
    {
        var kinds = JObject.Parse("{'1':'debuff','4':'boss','2':'used_super','3':'special'}");
        var done = JObject.Parse("{'0':true,'1':true,'2':true}");
        CollectionAssert.AreEqual(new[] { "NORMAL 5/6", "MINI BOSS 0/1", "BOSS 1/1", "SPECIAL 1/1", "SUPER 0/1" },
            ReelCarousel.BoxCounts(10, kinds, done));
    }

    [Test]
    public void DeeperLevelsHoldMoreBossesButKeepNormalBoxes()
    {
        double last = 0;
        foreach (int level in new[] { 5, 10, 20, 40, 1000 })
        {
            var o = new LocalReelServer().SetLevel(level);
            double hostile = ((JObject)o["kinds"]).Count / (double)(long)o["reel_count"];
            Assert.GreaterOrEqual(hostile, last - 0.05, "level " + level);     // box counts are whole numbers
            Assert.LessOrEqual(hostile, 0.70, "level " + level);
            last = hostile;
        }
    }

    [Test]
    public void AFullBarSavesARunThatEndsWithNoMissedBox()
    {
        Assert.IsTrue((bool)WithImposter(20, 0).Action(0, "special_roll")["dead"]);
        var server = WithImposter(20, 8);
        Assert.IsFalse((bool)server.Action(0, "special_roll")["dead"]);
        var saved = server.Action(1, "skip");
        Assert.IsNull(saved["error"]);
        Assert.AreEqual(50, (int)saved["hp"]);
    }
}
