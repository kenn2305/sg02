using System.Collections.Generic;
using UnityEngine;

public abstract class BoxArrival
{
    public abstract float Duration { get; }
    public virtual float ImpactAt => -1f;
    public virtual Vector2 Shake => Vector2.zero;
    public virtual bool StartsSpinning => false;
    public abstract void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under);
}

public class DropArrival : BoxArrival
{
    public override float Duration => 1.5f;
    public override float ImpactAt => 0.55f;
    public override Vector2 Shake => new Vector2(0.5f, 0.14f);
    public override bool StartsSpinning => true;

    public override void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under)
    {
        if (t >= ImpactAt)
        {
            ReelAnim.Thud(ref pose, t - ImpactAt);
            return;
        }
        under = from;
        ReelAnim.Fall(ref pose, t / ImpactAt);
    }
}

public class BlastArrival : BoxArrival
{
    private readonly bool evil;

    public BlastArrival(bool evil) => this.evil = evil;

    public override float Duration => 1.9f;
    public override float ImpactAt => 1.1f;
    public override Vector2 Shake => new Vector2(0.7f, 0.2f);
    public override bool StartsSpinning => !evil;

    public override void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under)
    {
        if (t >= ImpactAt)
        {
            ReelAnim.Pop(ref pose, t - ImpactAt);
            return;
        }
        model = from;
        ReelAnim.Rage(ref pose, t / ImpactAt, Time.time, evil);
    }
}

public class VanishArrival : BoxArrival
{
    public override float Duration => 0.4f;
    public override float ImpactAt => 0f;

    public override void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under)
    {
        model = from;
        ReelAnim.Vanish(ref pose, t / Duration, Time.time);
    }
}

public class PopArrival : BoxArrival
{
    public override float Duration => 0.8f;
    public override float ImpactAt => 0f;
    public override Vector2 Shake => new Vector2(0.25f, 0.07f);

    public override void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under) => ReelAnim.Pop(ref pose, t);
}

public class RiseArrival : BoxArrival
{
    public override float Duration => 1.1f;
    public override float ImpactAt => 0f;
    public override Vector2 Shake => new Vector2(0.9f, 0.1f);

    public override void Pose(ref ReelPose pose, float t, int from, ref int model, ref int under)
    {
        float k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
        pose.Move = new Vector3((ReelAnim.Noise(Mathf.Floor(t * 20f)) - 0.5f) * 0.3f * (1f - k), -2.6f * (1f - k), 0f);
        pose.Roll = 22f * (1f - k);
        pose.Tint = new Color(0.55f, 0.95f, 0.35f);
        pose.TintAmount = 0.9f * ReelAnim.Ending(t, Duration);
    }
}

public class BoxArrivals
{
    private sealed class Active
    {
        public Active(BoxArrival arrival, int from)
        {
            Arrival = arrival;
            From = from;
            Start = Time.time;
        }

        public BoxArrival Arrival { get; }
        public int From { get; }
        public float Start { get; }
        public bool Hit { get; private set; }
        public float Age => Time.time - Start;

        public bool TryHit()
        {
            if (Hit || Arrival.ImpactAt < 0f || Age < Arrival.ImpactAt) return false;
            Hit = true;
            return true;
        }
    }

    private static readonly BoxArrival Drop = new DropArrival();
    private static readonly BoxArrival Explode = new BlastArrival(false);
    private static readonly BoxArrival Unmask = new BlastArrival(true);
    private static readonly BoxArrival Vanish = new VanishArrival();
    private static readonly BoxArrival Pop = new PopArrival();
    private static readonly BoxArrival Rise = new RiseArrival();

    private readonly Dictionary<long, Active> active = new();
    private readonly LevelBoxes boxes;
    private readonly BoxModels models;
    private readonly ScreenShake shake;
    private readonly ToyBurst burst;

    public BoxArrivals(LevelBoxes boxes, BoxModels models, ScreenShake shake, ToyBurst burst)
    {
        this.boxes = boxes;
        this.models = models;
        this.shake = shake;
        this.burst = burst;
    }

    public void Clear() => active.Clear();
    public bool Has(long box) => active.ContainsKey(box);
    public float RevealImpact => Unmask.ImpactAt;

    public float Change(long box, string kind)
    {
        var was = boxes.KindOf(box);
        if (boxes.KindId(box) == kind) return 0f;
        int from = models.IdOf(box, boxes.Level, was);
        boxes.SetKind(box, kind);
        var now = BoxKind.Of(kind);
        boxes.Get(box).UseFaces(now.Faces);
        var arrival = Choose(was, now);
        return arrival == null ? 0f : Begin(box, arrival, from);
    }

    public float Revive(long box, string kind)
    {
        int from = models.IdOf(box, boxes.Level, boxes.KindOf(box));
        boxes.SetKind(box, string.IsNullOrEmpty(kind) ? null : kind);
        boxes.Revive(box);
        boxes.Get(box).UseFaces(boxes.KindOf(box).Faces);
        return Begin(box, Rise, from);
    }

    public float Reveal(long box)
    {
        boxes.Get(box).Freeze();
        boxes.SetKind(box, "used_imposter");
        return Begin(box, Unmask, models.IdOf(box, boxes.Level, BoxKind.Of("special")));
    }

    private static BoxArrival Choose(BoxKind was, BoxKind now)
    {
        if (now.IsSpecial) return was.IsSpecial || now.Id == "super" ? Explode : Drop;
        if (now.IsHostile) return Pop;
        if (now.Id != null && now.Id.StartsWith("used_")) return null;
        return was.IsSpecial ? Vanish : null;
    }

    private float Begin(long box, BoxArrival arrival, int from)
    {
        if (arrival.StartsSpinning) boxes.Get(box).StartSpin();
        active[box] = new Active(arrival, from);
        return arrival.Duration;
    }

    public void Apply(long box, Vector3 spot, ref ReelPose pose, ref int model, ref int under)
    {
        if (!active.TryGetValue(box, out var arriving)) return;
        float t = arriving.Age;
        var arrival = arriving.Arrival;
        if (t > arrival.Duration)
        {
            active.Remove(box);
            return;
        }
        if (arriving.TryHit())
        {
            burst.Play(spot, Looks.Plain);
            shake.Start(arrival.Shake.x, arrival.Shake.y);
        }
        arrival.Pose(ref pose, t, arriving.From, ref model, ref under);
    }
}
