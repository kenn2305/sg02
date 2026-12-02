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
    const float CorrectTime = 1.15f, WrongTime = 0.85f, RespinTime = 0.45f, SlideTime = 0.45f;

    static readonly Vector3 DroopMove = new Vector3(0f, -0.1f, 0f);
    static readonly Vector3 DroopEuler = new Vector3(0f, 0f, -5f);
    static readonly Color Gold = new Color(2.2f, 1.85f, 0.8f);
    static readonly Color Red = new Color(2f, 0.2f, 0.15f);
    static readonly Color Gloom = new Color(1f, 0.4f, 0.4f);
    const float GloomAmount = 0.45f;

    public static ReelPose Evaluate(ReelState r, float now)
    {
        var pose = ReelPose.Rest;
        if (r.mode == ReelState.Mode.Correct && now - r.resultAt < CorrectTime) Correct(ref pose, now - r.resultAt);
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

    // The "now!" signal: a sudden jolt upwards, then a fast rattle that dies away.
    // u runs from 0 to 1 over the (short) reaction window.
    public static void Cue(ref ReelPose pose, float u)
    {
        float jolt = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 2.4f));
        float fade = 1f - u;
        pose.move += new Vector3(Mathf.Sin(u * Mathf.PI * 18f) * 0.07f * fade, 0.2f * jolt, -0.16f * jolt);
        pose.euler.z += Mathf.Sin(u * Mathf.PI * 14f) * 9f * fade;
        pose.squash = Vector3.Scale(pose.squash, new Vector3(1f - 0.07f * jolt, 1f + 0.12f * jolt, 1f - 0.07f * jolt));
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
