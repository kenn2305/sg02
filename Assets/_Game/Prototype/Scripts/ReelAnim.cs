using UnityEngine;

public struct ReelPose
{
    public Vector3 Move { get; set; }
    public Vector3 Euler { get; set; }
    public Vector3 Squash { get; set; }
    public Color Tint { get; set; }
    public float TintAmount { get; set; }

    public float Yaw
    {
        get => Euler.y;
        set => Euler = new Vector3(Euler.x, value, Euler.z);
    }

    public float Roll
    {
        get => Euler.z;
        set => Euler = new Vector3(Euler.x, Euler.y, value);
    }

    public static ReelPose Rest => new ReelPose { Squash = Vector3.one, Tint = Color.white };
}

public static class ReelAnim
{
    public const float WrongTime = 0.85f, RespinTime = 0.45f;
    private const float SlideTime = 0.45f, GloomAmount = 0.45f;

    private static readonly Vector3 DroopMove = new Vector3(0f, -0.1f, 0f);
    private static readonly Vector3 DroopEuler = new Vector3(0f, 0f, -5f);
    public static readonly Color Gold = new Color(2.2f, 1.85f, 0.8f);
    public static readonly Color Red = new Color(2f, 0.2f, 0.15f);
    private static readonly Color Gloom = new Color(1f, 0.4f, 0.4f);

    public static ReelPose Evaluate(ReelState r, float now)
    {
        var pose = ReelPose.Rest;
        if (r.Mode == ReelMode.Correct && now - r.ResultAt < r.Look.Duration) r.Look.Pose(ref pose, now - r.ResultAt);
        else if (r.Mode == ReelMode.Wrong) Wrong(ref pose, now - r.ResultAt);
        else if (r.Mode == ReelMode.Spin && now - r.RespinAt < RespinTime) Respin(ref pose, (now - r.RespinAt) / RespinTime);
        return pose;
    }

    public static float Ending(float t, float span) => Mathf.Clamp01((span - t) / 0.5f);

    public static float Noise(float n) => Mathf.Repeat(Mathf.Sin(n * 91.7f + 13.1f) * 437.5f, 1f);

    public static void Squash(ref ReelPose pose, float s) => pose.Squash = new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f);

    public static void Slide(ref ReelPose pose, float t, int dir, float center)
    {
        if (t >= SlideTime) return;
        float u = Mathf.Clamp01(t / SlideTime);
        float hop = Mathf.Sin(Mathf.PI * u);

        pose.Move += new Vector3(0f, (0.025f + 0.055f * center) * hop, -0.12f * center * hop);
        pose.Roll += -dir * 3f * Mathf.Sin(u * Mathf.PI * 2f) * (1f - u);
        pose.Yaw += dir * 10f * center * Mathf.Sin(Mathf.PI * u) * (1f - u);
    }

    public static void Bounce(ref ReelPose pose, float t, float weight = 1f)
    {
        float u = Mathf.Repeat(t * 1.7f, 1f), hop = Mathf.Sin(Mathf.PI * u) * weight;
        pose.Move += new Vector3(0f, 0.2f * hop, -0.06f * hop);
        pose.Roll += Mathf.Sin(t * 1.7f * Mathf.PI * 2f) * 3f * weight;
        float land = Mathf.Clamp01(1f - u * 8f) * weight;
        pose.Squash = Vector3.Scale(pose.Squash, new Vector3(1f + 0.06f * land, 1f - 0.08f * land, 1f + 0.06f * land));
    }

    public static void Fall(ref ReelPose pose, float u)
    {
        pose.Move += new Vector3(0f, 9f * (1f - u * u), 0f);
        pose.Roll += (1f - u) * 25f;
    }

    public static void Thud(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / 0.7f);
        Squash(ref pose, 0.5f * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * (1f - k));
    }

    public static void Pop(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / 0.5f), s = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) - (1f - k) * (1f - k) * 0.6f;
        pose.Squash = Vector3.one * s;
    }

    public static void Rage(ref ReelPose pose, float u, float time, bool evil = false)
    {
        float amp = 0.04f + 0.45f * u * u;
        pose.Move += new Vector3(Mathf.Sin(time * 70f) * amp, Mathf.Sin(time * 53f) * amp * 0.5f, 0f);
        pose.Roll += Mathf.Sin(time * 61f) * 16f * u;
        pose.Tint = evil ? Red : Gold;
        pose.TintAmount = u * (0.5f + 0.5f * Mathf.Sin(time * 40f));
    }

    public static void Vanish(ref ReelPose pose, float u, float time)
    {
        pose.Squash = Vector3.one * Mathf.Max(0.02f, 1f - u * u);
        pose.Move += new Vector3(Mathf.Sin(time * 60f) * 0.1f * (1f - u), 0f, 0f);
    }

    private static void Wrong(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / WrongTime);
        float decay = (1f - k) * (1f - k);
        float sag = Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.65f);

        pose.Move = new Vector3(Mathf.Sin(t * 55f) * 0.28f * decay, 0f, 0.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f)))
                    + DroopMove * sag;
        pose.Euler = new Vector3(0f, 0f, Mathf.Sin(t * 43f) * 11f * decay) + DroopEuler * sag;
        pose.Tint = Color.Lerp(Red, Gloom, k);
        pose.TintAmount = Mathf.Lerp(0.95f, GloomAmount, k);
    }

    private static void Respin(ref ReelPose pose, float u)
    {
        float left = 1f - Mathf.SmoothStep(0f, 1f, u);
        float arc = Mathf.Sin(Mathf.PI * u);
        pose.Move = DroopMove * left + new Vector3(0f, 0.28f * arc, 0f);
        pose.Euler = DroopEuler * left + new Vector3(0f, Mathf.Sin(u * Mathf.PI * 2f) * 14f * left, 0f);
        Squash(ref pose, -0.1f * arc);
        pose.Tint = Gloom;
        pose.TintAmount = GloomAmount * left;
    }
}
