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
        // a solved box hands the view on to the next open one, unless the player was looking elsewhere or the level is over
        bool passed = (bool)reply["correct"] || reply["cards_fired"] is JArray fired && fired.Any(c => (string)c == "BANSHEE");
        if (passed && (bool?)reply["level_clear"] != true && (bool?)reply["dead"] != true)
            Queue.Add(new ActStep(() =>
            {
                if (Stage.Cursor.View == box) Stage.Cursor.MoveTo(Stage.Boxes.Frontier);
            }));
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
            Advance(reply, box, false);
            return;
        }
        if (reward == "tokens" && info["turns"] != null) reward = "rain";
        if (box >= 0)
        {
            Queue.Add(new LandStep(Stage, box, (int)info["face"], true, Looks.Of(reward), info, changes));
            Betray(box, info, null, changes);
            Arrive(changes.Arrivals(box));
        }
        var solved = info["solved"] as JArray ?? new JArray();
        foreach (JObject entry in solved)
        {
            long at = (long)entry["box"] - 1;
            Queue.Add(new FreeStep(Stage, entry, changes.TakeAt(at), changes.State));
            if (entry["special"] is JObject special) Betray(at, special, at, changes);
            Arrive(changes.Arrivals(at));
        }
        Advance(reply, box, solved.Count > 0);
    }

    // hands the view on to the next open box, unless the level is over or the player was looking at another box
    private void Advance(JObject reply, long box, bool freed)
    {
        if ((bool?)reply["level_clear"] == true || (bool?)reply["dead"] == true) return;
        Queue.Add(new ActStep(() =>
        {
            if (freed || Stage.Cursor.View == box) Stage.Cursor.MoveTo(Stage.Boxes.Frontier);
        }));
    }

    private void Betray(long box, JObject info, long? at, ReplyChanges changes)
    {
        if (info["betrayed"] is JObject) Queue.Add(new BetrayStep(Stage, box, info, changes.TakeBetrayal(at), changes.State));
    }

    private void Arrive(List<JToken> arrivals)
    {
        if (arrivals.Count > 0) Queue.Add(new ArriveStep(Stage, arrivals, false));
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
        var risen = events.Where(e => (string)e["type"] == "revive").ToList();
        var arrivals = changes.Arrivals(null);
        var boxes = arrivals.FindAll(a => (string)a["type"] == "box" && (string)a["source"] != "spawn");
        var specials = arrivals.FindAll(a => !boxes.Contains(a));

        Queue.Add(new ChangeStep(Stage, changes.TakeRest()));
        // the cards that acted take their turns from left to right, each hopping with its own numbers
        if (reply["cards_fired"] is JArray cards) PlayCards(cards.Values<string>().ToList(), changes);
        if (risen.Count > 0) Queue.Add(new ReviveStep(Stage, risen));
        if (boxes.Count > 0) Queue.Add(new ArriveStep(Stage, boxes, true));
        if (specials.Count > 0) Queue.Add(new ArriveStep(Stage, specials, false));

        bool dead = (bool?)reply["dead"] == true;
        if (dead || (bool?)reply["level_clear"] == true) Queue.Add(new ActStep(() => leave(dead)));
        else Queue.Add(new SettleStep(Stage, changes.State));
    }

    private void PlayCards(List<string> fired, ReplyChanges changes)
    {
        var held = changes.State.Cards;
        for (int i = 0; i < held.Length; i++)
        {
            if (!fired.Contains(held[i])) continue;
            bool copy = held[i] == "KITSUNE";      // it does the work of the card on its right, before that card does
            if (copy && i + 1 >= held.Length) continue;
            Queue.Add(new CardStep(Stage, held[i], changes.TakeCard(copy ? held[i + 1] : held[i], copy)));
        }
    }
}
