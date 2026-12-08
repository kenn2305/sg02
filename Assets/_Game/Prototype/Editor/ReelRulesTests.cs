using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public class ReelRulesTests
{
    private static string Settings()
    {
        string lua = File.ReadAllText("Assets/SaiGame/LuaScript/Scripts/reel_config.lua");
        int from = lua.IndexOf("function settings()", StringComparison.Ordinal);
        return Regex.Replace(lua.Substring(from, lua.IndexOf("function rand(", StringComparison.Ordinal) - from), "--.*", "");
    }

    private static object Value(string name) =>
        typeof(ReelRules).GetField(string.Concat(name.Split('_').Select(w => char.ToUpper(w[0]) + w.Substring(1))))?.GetValue(null);

    [Test]
    public void OfflineNumbersMatchTheLuaSettings()
    {
        var numbers = Regex.Matches(Settings(), @"(\w+)\s*=\s*([0-9.]+)\s*[,\r\n]").Cast<Match>().ToList();
        Assert.Greater(numbers.Count, 30);
        foreach (var m in numbers)
        {
            string name = m.Groups[1].Value;
            Assert.IsNotNull(Value(name), name + " has no copy in ReelRules");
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
            Assert.AreEqual(3, solved.Count);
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

    [Test]
    public void ASpecialOnADebuffBoxReplacesItForGood()
    {
        foreach (string action in new[] { "special_roll", "special_skip" })
        {
            var server = new LocalReelServer();
            server.SetLevel(3);
            server.Debug(new JObject { ["spawn"] = "debuff" });
            server.Run.PlaceSpecial(0, false, false);
            Assert.AreEqual("used_special", (string)server.Action(0, action)["kinds"]["0"], action);
        }
    }

    private static JObject Reroll(int poison, int haunted)
    {
        while (true)
        {
            var server = new LocalReelServer();
            server.SetLevel(2);
            if ((bool)server.Stop(0)["correct"]) continue;
            server.Run.CursePoison(poison);
            server.Run.CurseHaunted(haunted);
            server.Debug(new JObject { ["gold"] = 87 });
            return server.Action(0, "reroll");
        }
    }

    [Test]
    public void PoisonTakesAFiftiethOfTheGoldOnARerollAndKeepsItsTurns()
    {
        var o = Reroll(10, 0);
        Assert.AreEqual(86, (int)o["gold"]);
        Assert.AreEqual(10, (int)o["poison"]);
    }

    [Test]
    public void PoisonHurtsMoreHealsLessAndLastsByStops()
    {
        var run = new ReelRun();
        run.CursePoison(10);
        Assert.AreEqual(-6, run.ChangeHp(-5, "miss"));
        Assert.AreEqual(-36, run.ChangeHp(-30, "red_sword"));
        Assert.AreEqual(18, run.Heal(20, "level_clear"));

        var server = new LocalReelServer();
        server.SetLevel(2);
        server.Run.CursePoison(10);
        Assert.AreEqual(9, (int)server.Stop(0)["poison"]);
    }

    [Test]
    public void CardLockAndCoinThiefTakeOnlyTheTokensHeld()
    {
        var run = new ReelRun();
        run.SetTokens(2);
        Assert.AreEqual(2, run.LoseTokens(ReelRules.LockTokens, "card_lock"));
        Assert.AreEqual(0, run.Tokens);
        run.SetGold(100);
        var info = new JObject();
        new ThiefEffect().Apply(run, info);
        Assert.AreEqual(-35, (int)info["gold"]);
        Assert.AreEqual(0, (int)info["tokens"]);
    }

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
        Assert.AreEqual(0.10, boss / 4000.0, 0.02);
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
                Assert.AreEqual(pair.Key == "win" ? 1200 : 1360, pair.Value, 140, kind + " " + pair.Key);
        }
    }

    private static LocalReelServer WithImposter(int hp, int tokens)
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
        var done = new long[] { 0, 1, 2 };
        CollectionAssert.AreEqual(new[] { "NORMAL 5/6", "MINI BOSS 0/1", "BOSS 1/1", "SPECIAL 1/1", "SUPER 0/1" },
            BoxCounter.Count(10, kinds, done));
    }

    [Test]
    public void DeeperLevelsHoldMoreBossesButKeepNormalBoxes()
    {
        double last = 0;
        foreach (int level in new[] { 5, 10, 20, 40, 1000 })
        {
            var o = new LocalReelServer().SetLevel(level);
            double hostile = ((JObject)o["kinds"]).Count / (double)(long)o["reel_count"];
            Assert.GreaterOrEqual(hostile, last - 0.05, "level " + level);
            Assert.LessOrEqual(hostile, 0.70, "level " + level);
            last = hostile;
        }
    }

    [Test]
    public void TheDrumOnlySlowsDownOntoTheAskedFace()
    {
        for (int face = 0; face < 8; face++)
            foreach (double from in new[] { 0.0, 3.4, 117.99 })
            {
                var brake = new DrumBrake(from, 10f, face, 8, 1.1f);
                Assert.AreEqual(face, ReelState.Mod((long)brake.End, 8));
                double last = from, speed = 10.0;
                const float step = 0.05f;
                for (float t = step; t < brake.Duration + step; t += step)
                {
                    double now = brake.At(t), moved = (now - last) / step;
                    Assert.GreaterOrEqual(moved, -0.01, "backwards at " + t);
                    Assert.LessOrEqual(moved, speed + 0.05, "sped up at " + t);
                    speed = moved;
                    last = now;
                }
                Assert.AreEqual(brake.End, last, 0.001);
            }
    }

    [Test]
    public void PoppedNumbersSumToTheChange()
    {
        var beats = new[] { 0f, 1f, 2f, 3f, 4f, 5f, 6f, 7f };
        foreach (string type in new[] { "hp", "gold", "tokens" })
            for (int amount = -120; amount <= 120; amount++)
            {
                var pops = ChangeText.Split(new JToken[] { new JObject { ["type"] = type, ["amount"] = amount } }, beats);
                Assert.AreEqual(amount, pops.Sum(p => (int)p.Change["amount"]), type + " " + amount);
                Assert.LessOrEqual(pops.Count, beats.Length);
            }
        var halves = ChangeText.Split(new JToken[] { new JObject { ["type"] = "hp", ["amount"] = -30 } }, new[] { 0.15f, 0.6f });
        CollectionAssert.AreEqual(new[] { -15, -15 }, halves.Select(p => (int)p.Change["amount"]));
    }

    private static int After(JObject before, JObject reply, string type, int most) =>
        ((JArray)reply["events"]).Where(e => (string)e["type"] == type)
            .Aggregate((int)before[type], (value, e) => Math.Max(type == "gold" ? int.MinValue : 0, Math.Min(most, value + (int)e["amount"])));

    [Test]
    public void EveryReplyListsItsHealthGoldAndTokenChanges()
    {
        var pick = new System.Random(1);
        var server = new LocalReelServer();
        var last = server.SetLevel(8);
        int checkedReplies = 0;
        for (int n = 0; n < 6000; n++)
        {
            long next = 0;
            while (last["done"][next.ToString()] != null) next++;
            var special = ((JObject)last["kinds"]).Properties().FirstOrDefault(p => (string)p.Value == "special" || (string)p.Value == "super");
            JObject o;
            if (special != null && pick.Next(3) == 0) o = server.Action(long.Parse(special.Name), pick.Next(3) == 0 ? "special_skip" : "special_roll");
            else if (last["last_miss"] != null) o = server.Action(next, (int)last["tokens"] == 8 ? "skip" : "reroll");
            else if (pick.Next(10) == 0) o = server.Debug(new JObject { ["spawn"] = pick.Next(2) == 0 ? "boss" : "super" });
            else o = server.Stop(next);
            if (o["error"] != null) { last = server.SetLevel(8); continue; }
            if (o["action"] != null || o["symbol"] != null)
                if (!(bool)o["dead"])
                {
                    checkedReplies++;
                    Assert.AreEqual((int)o["hp"], After(last, o, "hp", 100), "hp " + o);
                    Assert.AreEqual((int)o["gold"], After(last, o, "gold", int.MaxValue), "gold " + o);
                    Assert.AreEqual((int)o["tokens"], After(last, o, "tokens", 8), "tokens " + o);
                }
            last = o;
        }
        Assert.Greater(checkedReplies, 3000);
    }

    [Test]
    public void ASkullOrZombieListsEveryBoxItCreates()
    {
        int seen = 0;
        for (int n = 0; n < 400; n++)
        {
            var server = new LocalReelServer();
            server.SetLevel(20);
            server.Debug(new JObject { ["spawn"] = n % 2 == 0 ? "debuff" : "boss" });
            var o = server.Stop(0);
            var effect = o["effect"];
            if (effect["boxes"] == null) continue;
            seen++;
            var boxes = ((JArray)o["events"]).Where(e => (string)e["type"] == "box").ToList();
            Assert.AreEqual((int)effect["boxes"], boxes.Count);
            foreach (var b in boxes) Assert.AreEqual("debuff", (string)o["kinds"][((long)b["box"]).ToString()]);
        }
        Assert.Greater(seen, 20);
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
