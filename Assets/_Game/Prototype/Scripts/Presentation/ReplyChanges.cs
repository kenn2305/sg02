using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public class ReplyChanges
{
    private const string Betrayal = "betrayer";

    private readonly List<JToken> left = new();
    private readonly List<JToken> arrivals = new();

    public ReplyChanges(JArray events, RunState state)
    {
        State = state;
        if (events == null) return;
        foreach (var entry in events)
        {
            string type = (string)entry["type"];
            if (type == "box" || type == "special") arrivals.Add(entry);
            else if (type != "revive") left.Add(entry);
        }
    }

    public RunState State { get; }

    public List<JToken> TakeImpact() => Take(c => c["at"] == null && (string)c["source"] != "level_clear" && (string)c["source"] != Betrayal);

    public List<JToken> TakeBetrayal(long? at) => Take(c => (long?)c["at"] == at && (string)c["source"] == Betrayal);

    public List<JToken> TakeAt(long box) => Take(c => (long?)c["at"] == box && (string)c["source"] != Betrayal);

    public List<JToken> TakeRest() => Take(c => true);

    public List<JToken> Arrivals(long? at) => arrivals.FindAll(a => (long?)a["at"] == at);

    private List<JToken> Take(Predicate<JToken> wanted)
    {
        var taken = left.FindAll(wanted);
        left.RemoveAll(taken.Contains);
        return taken;
    }
}
