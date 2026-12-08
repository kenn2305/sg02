using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public readonly struct ChangeLine
{
    public ChangeLine(string text, TextStyle style)
    {
        Text = text;
        Style = style;
    }

    public string Text { get; }
    public TextStyle Style { get; }
}

public readonly struct ChangePop
{
    public ChangePop(float at, JToken change)
    {
        At = at;
        Change = change;
    }

    public float At { get; }
    public JToken Change { get; }
}

public static class ChangeText
{
    private const int Chunk = 5;

    public static List<ChangePop> Split(IEnumerable<JToken> changes, IReadOnlyList<float> beats)
    {
        var order = new List<(string type, bool gain)>();
        var totals = new Dictionary<(string type, bool gain), int>();
        foreach (var change in changes)
        {
            int amount = (int)change["amount"];
            var key = ((string)change["type"], amount > 0);
            if (!totals.ContainsKey(key))
            {
                totals[key] = 0;
                order.Add(key);
            }
            totals[key] += amount;
        }

        var pops = new List<ChangePop>();
        foreach (var key in order)
        {
            int total = totals[key], size = Math.Abs(total);
            int wanted = key.type == "tokens" ? size : key.type == "cleanse" ? 1 : (size + Chunk - 1) / Chunk;
            int parts = Math.Min(Math.Max(wanted, 1), beats.Count);
            for (int i = 0; total != 0 && i < parts; i++)
            {
                int share = total * (i + 1) / parts - total * i / parts;
                float at = beats[parts == 1 ? 0 : i * (beats.Count - 1) / (parts - 1)];
                if (share != 0) pops.Add(new ChangePop(at, new JObject { ["type"] = key.type, ["amount"] = share }));
            }
        }
        pops.Sort((a, b) => a.At.CompareTo(b.At));
        return pops;
    }

    public static ChangeLine Line(JToken change)
    {
        int amount = (int)change["amount"];
        string number = amount > 0 ? "+" + amount : amount.ToString();
        switch ((string)change["type"])
        {
            case "hp": return new ChangeLine(number, amount > 0 ? TextStyle.Heal : TextStyle.Damage);
            case "gold": return new ChangeLine(number + " GOLD", amount > 0 ? TextStyle.Gold : TextStyle.Loss);
            case "tokens": return new ChangeLine(number + (Math.Abs(amount) == 1 ? " TOKEN" : " TOKENS"), amount > 0 ? TextStyle.Token : TextStyle.Loss);
            default: return new ChangeLine("-" + Math.Abs(amount) + " CURSE", TextStyle.Heal);
        }
    }
}
