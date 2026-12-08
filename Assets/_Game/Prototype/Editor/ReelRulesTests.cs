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
}
