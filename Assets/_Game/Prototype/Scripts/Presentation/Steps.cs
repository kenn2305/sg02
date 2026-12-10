using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public abstract class Step : IStep
{
    protected readonly Stage stage;

    protected Step(Stage stage) => this.stage = stage;

    public abstract IEnumerator Play();

    protected static IEnumerator Wait(float seconds)
    {
        for (float until = Time.time + seconds; Time.time < until;) yield return null;
    }

    protected IEnumerator Timed(float duration, IReadOnlyList<ChangePop> pops, float cueAt = 0f, Action cue = null)
    {
        float start = Time.time;
        float end = Mathf.Max(duration, cueAt, pops.Count > 0 ? pops[pops.Count - 1].At : 0f);
        int next = 0;
        while (true)
        {
            float t = Time.time - start;
            if (cue != null && t >= cueAt)
            {
                cue();
                cue = null;
            }
            while (next < pops.Count && pops[next].At <= t) stage.Pop(pops[next++]);
            if (t >= end) yield break;
            yield return null;
        }
    }
}

// A held card has its turn: it hops, calls out its name and its numbers pop up with it
public class CardStep : Step
{
    private const float Turn = 0.5f;

    private readonly string card;
    private readonly IReadOnlyList<JToken> changes;

    public CardStep(Stage stage, string card, IReadOnlyList<JToken> changes) : base(stage)
    {
        this.card = card;
        this.changes = changes;
    }

    public override IEnumerator Play()
    {
        stage.CardFired?.Invoke(card);
        stage.Toasts.Say(card, TextStyle.Title, CardCatalog.Tint(card));
        var timed = Timed(Turn, ChangeText.Split(changes, EffectLook.Instant));
        while (timed.MoveNext()) yield return null;
    }
}

public class ActStep : IStep
{
    private readonly Action act;

    public ActStep(Action act) => this.act = act;

    public IEnumerator Play()
    {
        act();
        yield break;
    }
}

public class LandStep : Step
{
    private readonly long box;
    private readonly int face;
    private readonly bool correct;
    private readonly EffectLook look;
    private readonly JObject info;
    private readonly List<JToken> changes;
    private readonly RunState state;

    public LandStep(Stage stage, long box, int face, bool correct, EffectLook look, JObject info, ReplyChanges reply) : base(stage)
    {
        changes = reply.TakeImpact();
        state = reply.State;
        this.box = box;
        this.face = face;
        this.correct = correct;
        this.look = look;
        this.info = info;
    }

    public override IEnumerator Play()
    {
        var reel = stage.Boxes.Get(box);
        reel.Land(face, correct, look);
        while (reel.Mode == ReelMode.Landing) yield return null;
        if (correct)
        {
            stage.Boxes.MarkSolved(box);
            stage.Impact(look);
            stage.BurstAt(box, look);
        }
        var timed = correct
            ? Timed(look.Duration, ChangeText.Split(changes, look.Beats), look.TitleAt, () => stage.Name(look, info, state))
            : Timed(ReelAnim.WrongTime, ChangeText.Split(changes, EffectLook.Instant));
        while (timed.MoveNext()) yield return null;
    }
}

public class RevealStep : Step
{
    private readonly long box;
    private readonly List<JToken> changes;
    private readonly Action cue;

    public RevealStep(Stage stage, long box, ReplyChanges reply, Action cue) : base(stage)
    {
        this.box = box;
        changes = reply.TakeImpact();
        this.cue = cue;
    }

    public override IEnumerator Play()
    {
        float duration = stage.Arrivals.Reveal(box);
        stage.Boxes.MarkSolved(box);
        float hit = stage.Arrivals.RevealImpact;
        var timed = Timed(duration, ChangeText.Split(changes, new[] { hit }), hit, cue);
        while (timed.MoveNext()) yield return null;
    }
}

public class RespinStep : Step
{
    private readonly long box;
    private readonly List<JToken> changes;

    public RespinStep(Stage stage, long box, ReplyChanges reply) : base(stage)
    {
        this.box = box;
        changes = reply.TakeImpact();
    }

    public override IEnumerator Play()
    {
        stage.Boxes.Get(box).Respin();
        var timed = Timed(ReelAnim.RespinTime, ChangeText.Split(changes, EffectLook.Instant));
        while (timed.MoveNext()) yield return null;
    }
}

public class SolveStep : Step
{
    private const float Stagger = 0.25f;

    private readonly IReadOnlyList<long> solved;
    private readonly List<JToken> changes;

    public SolveStep(Stage stage, IReadOnlyList<long> solved, ReplyChanges reply) : base(stage)
    {
        this.solved = solved;
        changes = reply.TakeImpact();
    }

    public override IEnumerator Play()
    {
        foreach (long box in solved)
        {
            stage.Boxes.Get(box).Celebrate(stage.Boxes.Target);
            stage.Boxes.MarkSolved(box);
            stage.BurstAt(box, Looks.Plain);
            var pause = Wait(Stagger);
            while (pause.MoveNext()) yield return null;
        }
        var timed = Timed(solved.Count > 0 ? Looks.Plain.Duration : 0f, ChangeText.Split(changes, EffectLook.Spread));
        while (timed.MoveNext()) yield return null;
    }
}

public class BetrayStep : Step
{
    private readonly long box;
    private readonly List<JToken> changes;
    private readonly JObject info;
    private readonly RunState state;

    public BetrayStep(Stage stage, long box, JObject info, List<JToken> changes, RunState state) : base(stage)
    {
        this.box = box;
        this.info = info;
        this.changes = changes;
        this.state = state;
    }

    public override IEnumerator Play()
    {
        var look = Looks.Betrayed;
        stage.Boxes.Get(box).React(look);
        stage.Impact(look);
        stage.BurstAt(box, look);
        var timed = Timed(look.Duration, ChangeText.Split(changes, look.Beats), look.TitleAt, () => stage.Name(look, info, state));
        while (timed.MoveNext()) yield return null;
    }
}

public class FreeStep : Step
{
    private const float FocusTime = 0.55f, ClearTime = 0.8f;

    private readonly JObject entry;
    private readonly List<JToken> changes;
    private readonly RunState state;

    public FreeStep(Stage stage, JObject entry, List<JToken> changes, RunState state) : base(stage)
    {
        this.entry = entry;
        this.changes = changes;
        this.state = state;
    }

    public override IEnumerator Play()
    {
        long box = (long)entry["box"] - 1;
        stage.Cursor.MoveTo(box);
        var focus = Wait(FocusTime);
        while (focus.MoveNext()) yield return null;
        var part = Open(box, entry["special"] as JObject);
        while (part.MoveNext()) yield return null;
    }

    private IEnumerator Open(long box, JObject special)
    {
        var reel = stage.Boxes.Get(box);
        string kind = (string)entry["kind"];
        if ((string)special?["kind"] == "dodged")
        {
            float reveal = stage.Arrivals.Reveal(box);
            stage.Boxes.MarkSolved(box);
            return Timed(reveal, ChangeText.Split(changes, EffectLook.Instant), stage.Arrivals.RevealImpact,
                () => stage.Toasts.Say("FREE IMPOSTER  NOTHING LOST", TextStyle.Title, Color.white));
        }
        if (special == null && kind != null)
        {
            reel.Celebrate(stage.Boxes.Target);
            stage.Boxes.MarkSolved(box);
            stage.BurstAt(box, Looks.Plain);
            stage.Toasts.Say(BoxKind.Of(kind).Title + " CLEARED", TextStyle.Title, BoxKind.Of(kind).TitleColor);
            return Timed(ClearTime, ChangeText.Split(changes, EffectLook.Instant));
        }
        return Roll(box, reel, special);
    }

    private IEnumerator Roll(long box, ReelState reel, JObject special)
    {
        string reward = (string)special?["kind"];
        if (reward == "tokens" && special["turns"] != null) reward = "rain";
        var look = Looks.Of(reward);
        reel.Land(special != null ? (int)special["face"] : stage.Boxes.Target, true, look);
        while (reel.Mode == ReelMode.Landing) yield return null;
        stage.Boxes.MarkSolved(box);
        stage.Impact(look);
        stage.BurstAt(box, look);
        var timed = Timed(special != null ? look.Duration : ClearTime, ChangeText.Split(changes, look.Beats), look.TitleAt,
            () => stage.Name(look, special, state));
        while (timed.MoveNext()) yield return null;
    }
}

public class ReviveStep : Step
{
    private const float SlideTime = 0.45f;

    private readonly IReadOnlyList<JToken> risen;

    public ReviveStep(Stage stage, IReadOnlyList<JToken> risen) : base(stage) => this.risen = risen;

    public override IEnumerator Play()
    {
        foreach (var entry in risen)
        {
            long box = (long)entry["box"];
            stage.Cursor.MoveTo(box);
            var slide = Wait(SlideTime);
            while (slide.MoveNext()) yield return null;
            float rise = stage.Arrivals.Revive(box, (string)entry["kind"]);
            stage.BurstAt(box, Looks.Of("zombie"));
            stage.Toasts.Say("BOX " + (box + 1) + " RISES", TextStyle.Title, Looks.Of("zombie").TitleColor);
            var wait = Wait(rise);
            while (wait.MoveNext()) yield return null;
        }
        stage.Cursor.MoveTo(stage.Boxes.Frontier);
    }
}

public class ArriveStep : Step
{
    private const float SlideTime = 0.45f;

    private readonly IReadOnlyList<JToken> arrivals;
    private readonly bool follow;

    public ArriveStep(Stage stage, IReadOnlyList<JToken> arrivals, bool follow) : base(stage)
    {
        this.arrivals = arrivals;
        this.follow = follow;
    }

    public override IEnumerator Play()
    {
        long home = stage.Cursor.View;
        bool moved = false;
        foreach (var arrival in arrivals)
        {
            long box = (long)arrival["box"];
            long away = Math.Abs(box - stage.Cursor.View);
            if (follow ? away > 0 : away > stage.SideCount)
            {
                stage.Cursor.MoveTo(box);
                moved = true;
                var slide = Wait(SlideTime);
                while (slide.MoveNext()) yield return null;
            }
            var wait = Wait(stage.Arrivals.Change(box, (string)arrival["kind"]));
            while (wait.MoveNext()) yield return null;
        }
        if (moved) stage.Cursor.MoveTo(home);
    }
}

public class ChangeStep : Step
{
    private const float ReadTime = 0.3f;

    private readonly IReadOnlyList<JToken> changes;

    public ChangeStep(Stage stage, IReadOnlyList<JToken> changes) : base(stage) => this.changes = changes;

    public override IEnumerator Play()
    {
        var pops = ChangeText.Split(changes, EffectLook.Spread);
        if (pops.Count == 0) yield break;
        var timed = Timed(pops[pops.Count - 1].At + ReadTime, pops);
        while (timed.MoveNext()) yield return null;
    }
}

public class SettleStep : Step
{
    private readonly RunState state;

    public SettleStep(Stage stage, RunState state) : base(stage) => this.state = state;

    public override IEnumerator Play()
    {
        var wait = Wait(stage.Settle(state));
        while (wait.MoveNext()) yield return null;
    }
}
