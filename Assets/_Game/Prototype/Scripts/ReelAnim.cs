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
    const float CorrectTime = 1.15f, DebuffTime = 1.5f, BossTime = 2.3f, WrongTime = 0.85f, RespinTime = 0.45f, SlideTime = 0.45f, JackpotTime = 2.3f, EffectTime = 1.8f;

    static readonly Vector3 DroopMove = new Vector3(0f, -0.1f, 0f);
    static readonly Vector3 DroopEuler = new Vector3(0f, 0f, -5f);
    static readonly Color Gold = new Color(2.2f, 1.85f, 0.8f);
    static readonly Color Red = new Color(2f, 0.2f, 0.15f);
    static readonly Color Gloom = new Color(1f, 0.4f, 0.4f);
    const float GloomAmount = 0.45f;

    public static ReelPose Evaluate(ReelState r, float now)
    {
        var pose = ReelPose.Rest;
        float span = SpanOf(r);
        if (r.mode == ReelState.Mode.Correct && now - r.resultAt < span)
        {
            float t = now - r.resultAt;
            switch (r.effect)
            {
                case "win": Jackpot(ref pose, t); break;
                case "sword": Slashed(ref pose, t); break;
                case "coin_thief": Shaken(ref pose, t); break;
                case "card_lock": Locked(ref pose, t); break;
                case "skull": Possessed(ref pose, t); break;
                case "poison": Poisoned(ref pose, t); break;
                case "red_sword": CrossCut(ref pose, t); break;
                case "card_collector": Collected(ref pose, t); break;
                case "haunted": Haunting(ref pose, t); break;
                case "zombie": Undead(ref pose, t); break;
                case "imposter": Glitch(ref pose, t); break;
                case "gold": Cheer(ref pose, t); break;
                case "pack": Flip(ref pose, t); break;
                case "heal": Heartbeat(ref pose, t); break;
                case "tokens": Hops(ref pose, t); break;
                case "complete": Shockwave(ref pose, t); break;
                case "rain": Dance(ref pose, t); break;
                default:
                    if (r.style == ReelState.Style.Normal) Correct(ref pose, t);
                    else Doom(ref pose, t, span, r.style == ReelState.Style.Boss);
                    break;
            }
        }
        else if (r.mode == ReelState.Mode.Wrong) Wrong(ref pose, now - r.resultAt);
        else if (r.mode == ReelState.Mode.Spin && now - r.respinAt < RespinTime) Respin(ref pose, (now - r.respinAt) / RespinTime);
        return pose;
    }

    // how long the animation of a finished box lasts
    public static float SpanOf(ReelState r) => r.effect == "win" ? JackpotTime : IsBossEffect(r.effect) ? BossTime : r.effect != null ? EffectTime
        : r.style == ReelState.Style.Boss ? BossTime : r.style == ReelState.Style.Debuff ? DebuffTime : CorrectTime;

    public static bool IsBossEffect(string effect) =>
        effect == "red_sword" || effect == "card_collector" || effect == "haunted" || effect == "zombie" || effect == "imposter";

    // fades a tint out over the last part of an animation
    static float Ending(float t, float span) => Mathf.Clamp01((span - t) / 0.5f);

    // Red Sword: cut one way, then the other
    static void CrossCut(ref ReelPose pose, float t)
    {
        float first = Mathf.Clamp01((t - 0.15f) / 0.08f), second = Mathf.Clamp01((t - 0.6f) / 0.08f);
        float back = 1f - Mathf.SmoothStep(0f, 1f, (t - 1.4f) / 0.7f);
        pose.move = new Vector3((0.9f * first - 1.8f * second) * back, -0.2f * first * back, 0f);
        pose.euler.z = (-34f * first + 70f * second) * back;
        Squash(ref pose, 0.18f * second * back);
        pose.tint = Red;
        pose.tintAmount = first * Ending(t, BossTime);
    }

    // Card Collector: dragged away into the dark, then thrown back, emptied
    static void Collected(ref ReelPose pose, float t)
    {
        const float away = 1.2f;
        if (t < away)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / away);
            pose.move = new Vector3(0f, 0.5f * u, 2.2f * u);
            pose.euler.y = 900f * u * u;
            pose.squash = Vector3.one * (1f - 0.45f * u);
        }
        else
        {
            float k = Mathf.Clamp01((t - away) / 0.22f);
            pose.move = new Vector3(0f, 0.5f * (1f - k), 2.2f * (1f - k) - 0.5f * Mathf.Sin(Mathf.PI * k));
            pose.squash = Vector3.one * (0.55f + 0.45f * k);
            if (k >= 1f) Thud(ref pose, t - away - 0.22f);
        }
        pose.tint = new Color(0.9f, 0.1f, 0.4f);
        pose.tintAmount = 0.75f * Ending(t, BossTime);
    }

    // Haunted: floats off the floor and blinks from side to side
    static void Haunting(ref ReelPose pose, float t)
    {
        float left = Ending(t, BossTime), step = Mathf.Floor(t * 6f);
        pose.move = new Vector3((Noise(step) - 0.5f) * 1.1f * left, (0.5f + 0.15f * Mathf.Sin(t * 4f)) * Mathf.Clamp01(t * 2f) * left, 0f);
        pose.euler = new Vector3(0f, Mathf.Sin(t * 2.5f) * 35f * left, Mathf.Sin(t * 3.3f) * 14f * left);
        pose.tint = new Color(1.1f, 1.4f, 2.4f);
        pose.tintAmount = (Noise(step * 3f) > 0.45f ? 0.9f : 0.15f) * left;
    }

    // Zombie: lurches about hunched over, one stiff step at a time, then twitches
    static void Undead(ref ReelPose pose, float t)
    {
        float left = Ending(t, BossTime), stride = t / 0.4f;
        float way = Mathf.Floor(stride) % 2f == 0f ? 1f : -1f, into = Mathf.SmoothStep(0f, 1f, (stride % 1f) * 2.5f);
        float lean = Mathf.Lerp(-way, way, into);
        pose.move = new Vector3(0.35f * lean * left, 0.18f * Mathf.Sin(Mathf.PI * into) * left, -0.25f * left);
        pose.euler = new Vector3(18f * left, 0f, 17f * lean * left);
        if (t > 1.3f) pose.euler.z += Mathf.Sin(t * 70f) * 10f * left;
        pose.tint = new Color(0.55f, 0.95f, 0.35f);
        pose.tintAmount = 0.8f * left;
    }

    // Imposter: the box breaks up like a bad signal
    static void Glitch(ref ReelPose pose, float t)
    {
        float left = Ending(t, BossTime), step = Mathf.Floor(t * 15f);
        pose.move = new Vector3((Noise(step) - 0.5f) * 1.2f * left, (Noise(step + 7f) - 0.5f) * 0.25f * left, 0f);
        Squash(ref pose, (Noise(step + 13f) - 0.5f) * 0.7f * left);
        pose.euler.y = Noise(step + 29f) > 0.8f ? 180f * left : 0f;
        pose.tint = Noise(step + 3f) > 0.5f ? Red : new Color(0.05f, 0.02f, 0.02f);
        pose.tintAmount = 0.9f * left;
    }

    // 0..1, the same for the same step: lets a pose jump about without flickering within one step
    static float Noise(float n) => Mathf.Repeat(Mathf.Sin(n * 91.7f + 13.1f) * 437.5f, 1f);

    // gold: two glad hops
    static void Cheer(ref ReelPose pose, float t)
    {
        float u = Mathf.Clamp01(t / 1.1f), hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
        pose.move = new Vector3(0f, 0.45f * hop, -0.35f * hop);
        Squash(ref pose, 0.2f * (1f - hop) * (1f - u));
        pose.tint = Gold;
        pose.tintAmount = Ending(t, EffectTime) * (0.6f + 0.4f * Mathf.Sin(t * 20f));
    }

    // card pack: turns over once like a card
    static void Flip(ref ReelPose pose, float t)
    {
        float u = Mathf.SmoothStep(0f, 1f, t / 0.7f), arc = Mathf.Sin(Mathf.PI * u);
        pose.euler.y = 360f * u;
        pose.move = new Vector3(0f, 0.35f * arc, -0.8f * arc);
        pose.squash = Vector3.one * (1f + 0.15f * arc);
        pose.tint = new Color(1.2f, 1.4f, 2f);
        pose.tintAmount = 0.7f * Ending(t, EffectTime);
    }

    // heal: swells twice like a heartbeat
    static void Heartbeat(ref ReelPose pose, float t)
    {
        float beat = Beat(t, 0.1f) + 0.7f * Beat(t, 0.4f) + Beat(t, 0.9f) + 0.7f * Beat(t, 1.2f);
        pose.squash = Vector3.one * (1f + 0.17f * beat);
        pose.tint = new Color(2f, 0.8f, 1.1f);
        pose.tintAmount = Mathf.Clamp01(0.25f + beat * 0.6f) * Ending(t, EffectTime);
    }

    static float Beat(float t, float at) => t < at || t > at + 0.25f ? 0f : Mathf.Sin((t - at) / 0.25f * Mathf.PI);

    // tokens: three quick little hops, one for each coin
    static void Hops(ref ReelPose pose, float t)
    {
        float u = t / 0.28f, hop = u < 3f ? Mathf.Sin(Mathf.PI * (u % 1f)) : 0f;
        pose.move = new Vector3(0f, 0.3f * hop, 0f);
        pose.euler.z = u < 3f ? (Mathf.Floor(u) - 1f) * 9f * hop : 0f;
        Squash(ref pose, -0.1f * hop);
        pose.tint = new Color(2.1f, 1.4f, 0.4f);
        pose.tintAmount = (0.3f + 0.6f * hop) * Ending(t, EffectTime);
    }

    // complete boxes: crouches, then punches forward and spins like a top
    static void Shockwave(ref ReelPose pose, float t)
    {
        const float crouch = 0.25f;
        if (t < crouch) Squash(ref pose, 0.35f * t / crouch);
        else
        {
            float u = Mathf.Clamp01((t - crouch) / 0.8f), arc = Mathf.Sin(Mathf.PI * u);
            pose.move = new Vector3(0f, 0.3f * arc, -1f * arc);
            pose.euler.z = -360f * Mathf.SmoothStep(0f, 1f, u);
            pose.squash = Vector3.one * (1f + 0.2f * arc);
        }
        pose.tint = new Color(0.5f, 1.4f, 2.6f);
        pose.tintAmount = 0.8f * Ending(t, EffectTime);
    }

    // Super token rain: sways from side to side in it
    static void Dance(ref ReelPose pose, float t)
    {
        float left = Ending(t, EffectTime), swing = Mathf.Sin(t * 9f);
        pose.move = new Vector3(0.3f * swing * left, 0.18f * Mathf.Abs(swing) * left, 0f);
        pose.euler = new Vector3(0f, 25f * swing * left, -11f * swing * left);
        pose.tint = new Color(0.9f, 1.5f, 2.4f);
        pose.tintAmount = 0.6f * left;
    }

    // charges up, leaps at the player spinning twice, slams down and struts, flashing gold
    static void Jackpot(ref ReelPose pose, float t)
    {
        const float charge = 0.45f, air = 0.9f;
        if (t < charge)
        {
            float u = t / charge;
            pose.move = new Vector3(Mathf.Sin(t * 80f) * 0.09f * u, 0f, 0f);
            Squash(ref pose, 0.24f * u);
        }
        else if (t < charge + air)
        {
            float u = (t - charge) / air, arc = Mathf.Sin(Mathf.PI * u);
            pose.move = new Vector3(0f, 0.8f * arc, -1.1f * arc);
            pose.euler.y = 720f * Mathf.SmoothStep(0f, 1f, u);
            pose.squash = Vector3.one * (1f + 0.22f * arc);
        }
        else
        {
            float v = Mathf.Clamp01((t - charge - air) / (JackpotTime - charge - air));
            Squash(ref pose, 0.36f * Mathf.Cos(v * Mathf.PI * 5f) * (1f - v) * (1f - v));
            pose.euler.z = Mathf.Sin(v * Mathf.PI * 6f) * 9f * (1f - v);
        }
        pose.tint = Gold;
        pose.tintAmount = Mathf.Clamp01((1f - t / JackpotTime) * 1.6f) * (0.6f + 0.4f * Mathf.Sign(Mathf.Sin(t * 22f)));
    }

    // Sword: struck once, knocked far to the side, then staggers back upright
    static void Slashed(ref ReelPose pose, float t)
    {
        const float hit = 0.12f;
        if (t < hit) { pose.euler.z = 8f * t / hit; return; }
        float k = Mathf.Clamp01((t - hit) / (EffectTime - hit)), back = 1f - Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.65f);
        pose.move = new Vector3(0.7f * back, -0.15f * back, 0.2f * back);
        pose.euler.z = -34f * back + Mathf.Sin(t * 40f) * 6f * (1f - k) * (1f - k);
        pose.tint = Red;
        pose.tintAmount = Mathf.Clamp01(1f - k * 1.3f);
    }

    // Coin Thief: held upside down and shaken until the coins fall out
    static void Shaken(ref ReelPose pose, float t)
    {
        float up = Mathf.SmoothStep(0f, 1f, t / 0.3f), down = Mathf.SmoothStep(0f, 1f, (t - 1.35f) / 0.4f);
        float held = up * (1f - down);
        pose.euler.z = 180f * up + 180f * down;
        pose.move = new Vector3(Mathf.Sin(t * 23f) * 0.07f * held, (0.35f + Mathf.Abs(Mathf.Sin(t * 17f)) * 0.3f) * held, 0f);
        pose.tint = new Color(0.55f, 0.5f, 0.4f);
        pose.tintAmount = 0.6f * held;
    }

    // Card Lock: squeezed in two sharp clicks, rigid and iron grey
    static void Locked(ref ReelPose pose, float t)
    {
        float clicks = Mathf.Clamp01((t - 0.1f) / 0.06f) * 0.5f + Mathf.Clamp01((t - 0.55f) / 0.06f) * 0.5f;
        float release = Mathf.SmoothStep(0f, 1f, (t - 1.45f) / 0.35f), held = clicks * (1f - release);
        float jolt = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.16f) * 8f) + Mathf.Max(0f, 1f - Mathf.Abs(t - 0.61f) * 8f);
        pose.move = new Vector3(Mathf.Sin(t * 90f) * 0.08f * jolt, 0f, 0f);
        Squash(ref pose, -0.22f * held);
        pose.tint = new Color(0.45f, 0.55f, 0.75f);
        pose.tintAmount = 0.85f * held;
    }

    // Skull: lifted slowly off the floor, trembling, then dropped
    static void Possessed(ref ReelPose pose, float t)
    {
        const float drop = 1.2f;
        if (t < drop)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / drop);
            pose.move = new Vector3(Mathf.Sin(t * 65f) * 0.04f * u, 0.75f * u, 0f);
            pose.euler = new Vector3(-12f * u, Mathf.Sin(t * 3f) * 20f * u, Mathf.Sin(t * 5f) * 7f * u);
            Squash(ref pose, -0.08f * u);
        }
        else
        {
            float k = Mathf.Clamp01((t - drop) / (EffectTime - drop)), fall = Mathf.Clamp01(k * 5f);
            pose.move = new Vector3(0f, 0.75f * (1f - fall * fall), 0f);
            Squash(ref pose, k < 0.2f ? 0f : 0.4f * (1f - k) * Mathf.Cos((k - 0.2f) * 14f));
        }
        pose.tint = new Color(1.7f, 1.75f, 1.6f);
        pose.tintAmount = Mathf.Clamp01((EffectTime - t) * 2f) * (0.35f + 0.35f * Mathf.Sin(t * 26f));
    }

    // Poison: goes soft, wobbles like jelly and sways, turning green
    static void Poisoned(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / EffectTime), decay = 1f - k;
        Squash(ref pose, 0.3f * Mathf.Sin(t * 13f) * decay);
        pose.move = new Vector3(Mathf.Sin(t * 5f) * 0.22f * decay, 0f, 0f);
        pose.euler.z = Mathf.Sin(t * 6.5f) * 15f * decay;
        pose.tint = new Color(0.45f, 1.8f, 0.2f);
        pose.tintAmount = Mathf.Clamp01(decay * 1.8f) * (0.65f + 0.2f * Mathf.Sin(t * 9f));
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

    // A Special box shaking harder and harder before it bursts (gold, or red for an Imposter). u: 0..1.
    public static void Rage(ref ReelPose pose, float u, float time, bool evil = false)
    {
        float amp = 0.04f + 0.45f * u * u;
        pose.move += new Vector3(Mathf.Sin(time * 70f) * amp, Mathf.Sin(time * 53f) * amp * 0.5f, 0f);
        pose.euler.z += Mathf.Sin(time * 61f) * 16f * u;
        pose.tint = evil ? Red : Gold;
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
