using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public class ReplyChanges
{
    private readonly List<JToken> left = new();

    public ReplyChanges(JArray events, RunState state)
    {
        State = state;
        if (events == null) return;
        foreach (var entry in events)
        {
            string type = (string)entry["type"];
            if (type != "box" && type != "special") left.Add(entry);
        }
    }

    public RunState State { get; }

    public List<JToken> TakeImpact()
    {
        var taken = left.FindAll(change => (string)change["source"] != "level_clear");
        left.RemoveAll(taken.Contains);
        return taken;
    }

    public List<JToken> TakeRest()
    {
        var taken = new List<JToken>(left);
        left.Clear();
        return taken;
    }
}
