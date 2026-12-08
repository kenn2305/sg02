using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public interface IReplyPresenter
{
    void Present(JObject reply, long box, ReplyChanges changes);
}

public abstract class ReplyPresenter : IReplyPresenter
{
    protected static readonly Color Warning = new Color(1f, 0.3f, 0.25f);
    protected static readonly Color Ghost = new Color(0.8f, 0.5f, 1f);
    protected static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

    protected ReplyPresenter(Stage stage, PresentationQueue queue)
    {
        Stage = stage;
        Queue = queue;
    }

    protected Stage Stage { get; }
    protected PresentationQueue Queue { get; }

    public abstract void Present(JObject reply, long box, ReplyChanges changes);

    protected void Say(string text, Color color) => Queue.Add(new ActStep(() => Shout(text, color)));

    protected void Shout(string text, Color color) => Stage.Toasts.Say(text, TextStyle.Title, color);
}

public class StopPresenter : ReplyPresenter
{
    public StopPresenter(Stage stage, PresentationQueue queue) : base(stage, queue) { }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        if (box < 0) return;
        var effect = reply["effect"] as JObject;
        Queue.Add(new LandStep(Stage, box, (int)reply["symbol"], (bool)reply["correct"], Looks.Of((string)effect?["effect"]), effect, changes));
    }
}

public class RerollPresenter : ReplyPresenter
{
    public RerollPresenter(Stage stage, PresentationQueue queue) : base(stage, queue) { }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        Queue.Add(new RespinStep(Stage, Stage.Boxes.Frontier, changes));
        string turned = (string)reply["haunted_turned"];
        if (turned != null) Say("HAUNTED! " + BoxKind.Of(turned).Title, Ghost);
    }
}

public class TokenSkipPresenter : ReplyPresenter
{
    public TokenSkipPresenter(Stage stage, PresentationQueue queue) : base(stage, queue) { }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        long skipped = Stage.Boxes.Frontier;
        bool clear = (bool)reply["level_clear"];
        Queue.Add(new SolveStep(Stage, new[] { skipped }, changes));
        Queue.Add(new ActStep(() =>
        {
            if (!clear && Stage.Cursor.View == skipped && skipped + 1 < Stage.Boxes.Count) Stage.Cursor.Move(1);
        }));
    }
}

public class SpecialRollPresenter : ReplyPresenter
{
    public SpecialRollPresenter(Stage stage, PresentationQueue queue) : base(stage, queue) { }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        var info = (JObject)reply["special"];
        string reward = (string)info["kind"];
        if (reward == "imposter")
        {
            if (box >= 0) Queue.Add(new RevealStep(Stage, box, changes, () => Shout("IMPOSTER!", Warning)));
            else Say("IMPOSTER!", Warning);
            return;
        }
        if (reward == "tokens" && info["turns"] != null) reward = "rain";
        if (box >= 0) Queue.Add(new LandStep(Stage, box, (int)info["face"], true, Looks.Of(reward), info, changes));
        if (info["solved"] is JArray solved)
            Queue.Add(new SolveStep(Stage, solved.Select(b => (long)b["box"] - 1).ToList(), changes));
    }
}

public class SpecialSkipPresenter : ReplyPresenter
{
    public SpecialSkipPresenter(Stage stage, PresentationQueue queue) : base(stage, queue) { }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        bool fake = (bool?)reply["special"]["imposter"] == true;
        if (box >= 0)
        {
            if (fake) Queue.Add(new RevealStep(Stage, box, changes, () => Shout("IMPOSTER DODGED", Gold)));
            else Queue.Add(new LandStep(Stage, box, 0, true, Looks.Plain, null, changes));
        }
        else if (fake) Say("IMPOSTER DODGED", Gold);
    }
}

public class AftermathPresenter : ReplyPresenter
{
    private readonly Action<bool> leave;

    public AftermathPresenter(Stage stage, PresentationQueue queue, Action<bool> leave) : base(stage, queue)
    {
        this.leave = leave;
    }

    public override void Present(JObject reply, long box, ReplyChanges changes)
    {
        var events = reply["events"] as JArray ?? new JArray();
        var boxes = new List<JToken>();
        var specials = new List<JToken>();
        foreach (var entry in events)
        {
            string type = (string)entry["type"];
            if (type == "box") boxes.Add(entry);
            else if (type == "special") specials.Add(entry);
        }

        Queue.Add(new ChangeStep(Stage, changes.TakeRest()));
        if (boxes.Count > 0) Queue.Add(new ArriveStep(Stage, boxes, true));
        if (specials.Count > 0) Queue.Add(new ArriveStep(Stage, specials, false));

        bool dead = (bool?)reply["dead"] == true;
        if (dead || (bool?)reply["level_clear"] == true) Queue.Add(new ActStep(() => leave(dead)));
        else Queue.Add(new SettleStep(Stage, changes.State));
    }
}
