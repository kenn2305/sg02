using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class Stage
{
    private readonly ToyBurst burst;
    private readonly ScreenFlash flash;
    private readonly ScreenShake shake;
    private readonly Func<Vector3> burstSpot;

    public Stage(LevelBoxes boxes, CarouselCursor cursor, BoxArrivals arrivals, ToyBurst burst, ScreenFlash flash,
                 Toasts toasts, ScreenShake shake, DisplayStats stats, Func<Vector3> burstSpot, int sideCount)
    {
        Boxes = boxes;
        Cursor = cursor;
        Arrivals = arrivals;
        this.burst = burst;
        this.flash = flash;
        Toasts = toasts;
        this.shake = shake;
        Stats = stats;
        this.burstSpot = burstSpot;
        SideCount = sideCount;
    }

    public LevelBoxes Boxes { get; }
    public CarouselCursor Cursor { get; }
    public BoxArrivals Arrivals { get; }
    public Toasts Toasts { get; }
    public DisplayStats Stats { get; }
    public int SideCount { get; }
    public Action<string> CardFired { get; set; }     // makes the held card of that name hop

    public void Pop(ChangePop pop)
    {
        Stats.Apply(pop.Change);
        var line = ChangeText.Line(pop.Change);
        Toasts.Say(line.Text, line.Style);
    }

    public void Name(EffectLook look, JObject info, RunState state)
    {
        string title = look.Title(info);
        if (title != null) Toasts.Say(title, TextStyle.Title, look.TitleColor);
        Stats.SnapCurses(state);
    }

    public void Impact(EffectLook look)
    {
        if (look.Washes) flash.Play(look);
        shake.Start(look.Shake.x, look.Shake.y);
    }

    public void BurstAt(long box, EffectLook look)
    {
        if (box == Cursor.View) burst.Play(burstSpot(), look);
    }

    public float Settle(RunState state)
    {
        foreach (long box in LevelBoxes.Numbers(state.Done))
        {
            if (Boxes.IsSolved(box)) continue;
            Boxes.MarkSolved(box);
            var reel = Boxes.Get(box);
            if (reel.Rolling) reel.SetDone(Boxes.Target);
        }

        float longest = 0f;
        var changed = new System.Collections.Generic.HashSet<long>(LevelBoxes.Numbers(Boxes.Kinds));
        changed.UnionWith(LevelBoxes.Numbers(state.Kinds));
        foreach (long box in changed) longest = Mathf.Max(longest, Arrivals.Change(box, (string)state.Kinds?[box.ToString()]));
        Stats.Snap(state);
        return longest;
    }
}
