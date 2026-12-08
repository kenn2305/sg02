using UnityEngine;

public struct ReelPose
{
    public Vector3 move, euler, squash;
    public Color tint;
    public float tintAmount;

    public static ReelPose Rest => new ReelPose { squash = Vector3.one, tint = Color.white };
}

// Procedural animations of a whole box: correct stop, wrong stop, reroll and switching boxes.
public static class ReelAnim
{
    const float CorrectTime = 1.15f, DebuffTime = 1.5f, BossTime = 2.3f, WrongTime = 0.85f, RespinTime = 0.45f, SlideTime = 0.45f;

    static readonly Vector3 DroopMove = new Vector3(0f, -0.1f, 0f);
    static readonly Vector3 DroopEuler = new Vector3(0f, 0f, -5f);
    static readonly Color Gold = new Color(2.2f, 1.85f, 0.8f);
    static readonly Color Red = new Color(2f, 0.2f, 0.15f);
    static readonly Color Gloom = new Color(1f, 0.4f, 0.4f);
    const float GloomAmount = 0.45f;

    public static ReelPose Evaluate(ReelState r, float now)
    {
        var pose = ReelPose.Rest;
        float span = r.style == ReelState.Style.Boss ? BossTime : r.style == ReelState.Style.Debuff ? DebuffTime : CorrectTime;
        if (r.mode == ReelState.Mode.Correct && now - r.resultAt < span)
        {
            if (r.style == ReelState.Style.Normal) Correct(ref pose, now - r.resultAt);
            else Doom(ref pose, now - r.resultAt, span, r.style == ReelState.Style.Boss);
        }
        else if (r.mode == ReelState.Mode.Wrong) Wrong(ref pose, now - r.resultAt);
        else if (r.mode == ReelState.Mode.Spin && now - r.respinAt < RespinTime) Respin(ref pose, (now - r.respinAt) / RespinTime);
        return pose;
    }

    // Played on top of the state pose after PREV / NEXT. dir: +1 = next, -1 = previous.
    // center: 1 for the box in the middle, 0 for a box one slot or more away.
    // Deliberately gentle: it happens on every step.
    public static void Slide(ref ReelPose pose, float t, int dir, float center)
    {
        if (t >= SlideTime) return;
        float u = Mathf.Clamp01(t / SlideTime);
        float hop = Mathf.Sin(Mathf.PI * u);

        pose.move += new Vector3(0f, (0.025f + 0.055f * center) * hop, -0.12f * center * hop);
        pose.euler.z += -dir * 3f * Mathf.Sin(u * Mathf.PI * 2f) * (1f - u);
        pose.euler.y += dir * 10f * center * Mathf.Sin(Mathf.PI * u) * (1f - u);
    }

    // A bouncing box hops without stopping until it is rolled: its roll always hits.
    // weight: 1 = full hop, fading to 0 so the box settles instead of snapping back when it is stopped.
    public static void Bounce(ref ReelPose pose, float t, float weight = 1f)
    {
        float u = Mathf.Repeat(t * 1.7f, 1f), hop = Mathf.Sin(Mathf.PI * u) * weight;
        pose.move += new Vector3(0f, 0.2f * hop, -0.06f * hop);
        pose.euler.z += Mathf.Sin(t * 1.7f * Mathf.PI * 2f) * 3f * weight;
        float land = Mathf.Clamp01(1f - u * 8f) * weight;     // squashed for a moment on each landing
        pose.squash = Vector3.Scale(pose.squash, new Vector3(1f + 0.06f * land, 1f - 0.08f * land, 1f + 0.06f * land));
    }

    // A box falls from high above. u: 0..1 over the fall.
    public static void Fall(ref ReelPose pose, float u)
    {
        pose.move += new Vector3(0f, 9f * (1f - u * u), 0f);
        pose.euler.z += (1f - u) * 25f;
    }

    // Flattened by an impact, then springs back. t in seconds after the hit.
    public static void Thud(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / 0.7f);
        Squash(ref pose, 0.5f * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * (1f - k));
    }

    // Grows into place with an overshoot. t in seconds after the box appears.
    public static void Pop(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / 0.5f), s = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) - (1f - k) * (1f - k) * 0.6f;
        pose.squash = Vector3.one * s;
    }

    // A Special box shaking harder and harder before it bursts. u: 0..1.
    public static void Rage(ref ReelPose pose, float u, float time)
    {
        float amp = 0.04f + 0.45f * u * u;
        pose.move += new Vector3(Mathf.Sin(time * 70f) * amp, Mathf.Sin(time * 53f) * amp * 0.5f, 0f);
        pose.euler.z += Mathf.Sin(time * 61f) * 16f * u;
        pose.tint = Gold;
        pose.tintAmount = u * (0.5f + 0.5f * Mathf.Sin(time * 40f));
    }

    // The box is gone: it shrinks away. u: 0..1.
    public static void Vanish(ref ReelPose pose, float u, float time)
    {
        pose.squash = Vector3.one * Mathf.Max(0.02f, 1f - u * u);
        pose.move += new Vector3(Mathf.Sin(time * 60f) * 0.1f * (1f - u), 0f, 0f);
    }

    // After a Debuff or Boss roll: the box slams down, rattles, and glows sick purple (Boss: red, longer, harder).
    static void Doom(ref ReelPose pose, float t, float span, bool boss)
    {
        float k = Mathf.Clamp01(t / span), decay = (1f - k) * (1f - k);
        float slam = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.25f));
        float power = boss ? 1.6f : 1f;
        pose.move = new Vector3(Mathf.Sin(t * 48f) * 0.2f * decay * power, -0.18f * slam * power, 0.35f * slam);
        pose.euler = new Vector3(0f, 0f, Mathf.Sin(t * 37f) * 9f * decay * power);
        Squash(ref pose, 0.34f * slam * power - 0.1f * Mathf.Sin(t * 18f) * decay);
        pose.tint = boss ? new Color(2.4f, 0.12f, 0.1f) : new Color(1.3f, 0.35f, 1.9f);
        pose.tintAmount = Mathf.Clamp01(decay * (0.8f + 0.2f * Mathf.Sin(t * 30f)) * (boss ? 1.1f : 0.9f));
    }

    // crouch, jump with a full twirl, bouncy landing, gold flashes
    static void Correct(ref ReelPose pose, float t)
    {
        const float crouch = 0.12f, air = 0.5f;
        if (t < crouch)
        {
            Squash(ref pose, 0.16f * Mathf.Sin(Mathf.PI * 0.5f * t / crouch));
        }
        else if (t < crouch + air)
        {
            float u = (t - crouch) / air, arc = 4f * u * (1f - u);
            pose.move = new Vector3(0f, 0.55f * arc, -0.7f * arc);
            pose.euler.y = 360f * Mathf.SmoothStep(0f, 1f, u);
            Squash(ref pose, Mathf.Lerp(0.16f, 0f, u * 4f) - 0.12f * arc);
        }
        else
        {
            float v = (t - crouch - air) / (CorrectTime - crouch - air);
            Squash(ref pose, 0.18f * Mathf.Sin(v * Mathf.PI * 3f) * (1f - v));
        }
        pose.tint = Gold;
        pose.tintAmount = Mathf.Clamp01((1f - t / CorrectTime) * (0.75f + 0.25f * Mathf.Sin(t * 24f)));
    }

    // violent shake and recoil, then the box sags until it is rerolled
    static void Wrong(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / WrongTime);
        float decay = (1f - k) * (1f - k);
        float sag = Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.65f);

        pose.move = new Vector3(Mathf.Sin(t * 55f) * 0.28f * decay, 0f, 0.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f)))
                    + DroopMove * sag;
        pose.euler = new Vector3(0f, 0f, Mathf.Sin(t * 43f) * 11f * decay) + DroopEuler * sag;
        pose.tint = Color.Lerp(Red, Gloom, k);
        pose.tintAmount = Mathf.Lerp(0.95f, GloomAmount, k);
    }

    // shake off the sag with a small hop
    static void Respin(ref ReelPose pose, float u)
    {
        float left = 1f - Mathf.SmoothStep(0f, 1f, u);
        float arc = Mathf.Sin(Mathf.PI * u);
        pose.move = DroopMove * left + new Vector3(0f, 0.28f * arc, 0f);
        pose.euler = DroopEuler * left + new Vector3(0f, Mathf.Sin(u * Mathf.PI * 2f) * 14f * left, 0f);
        Squash(ref pose, -0.1f * arc);
        pose.tint = Gloom;
        pose.tintAmount = GloomAmount * left;
    }

    // positive = flatter and wider, negative = taller and thinner
    static void Squash(ref ReelPose pose, float s) => pose.squash = new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f);
}
