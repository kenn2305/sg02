using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class SwordLook : MiniBossLook
{
    private static readonly float[] Hits = { 0.12f };
    public override IReadOnlyList<float> Beats => Hits;
    public override Color Wash => new Color(0.9f, 0.05f, 0.05f);
    public override string Title(JObject info) => "SWORD";
    public override void Overlay(float t, float lit) => ScreenCut.Draw(t, -28f, lit);

    public override void Pose(ref ReelPose pose, float t)
    {
        const float hit = 0.12f;
        if (t < hit)
        {
            pose.Roll = 8f * t / hit;
            return;
        }
        float k = Mathf.Clamp01((t - hit) / (Duration - hit)), back = 1f - Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.65f);
        pose.Move = new Vector3(0.7f * back, -0.15f * back, 0.2f * back);
        pose.Roll = -34f * back + Mathf.Sin(t * 40f) * 6f * (1f - k) * (1f - k);
        pose.Tint = ReelAnim.Red;
        pose.TintAmount = Mathf.Clamp01(1f - k * 1.3f);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Shape = new Vector3(2.8f, 0.28f, 0.28f);
        p.Colour = i % 4 == 0 ? PieceColor.Cream : PieceColor.Red;
        float along = Random.Range(-1.2f, 1.2f);
        p.From = centre + new Vector3(along, along * 0.7f, -0.2f);
        p.Velocity = new Vector3(Random.Range(2f, 6f), Random.Range(-1f, 3f), Random.Range(-1f, 0f));
        p.Delay = 0.12f;
        p.Still = true;
        p.Tilt = 35f;
    }
}

public class CoinThiefLook : MiniBossLook
{
    private static readonly float[] Hits = Every(0.3f, 0.1f, 8);
    public override IReadOnlyList<float> Beats => Hits;
    public override Color Wash => new Color(0.7f, 0.55f, 0.1f);
    public override string Title(JObject info) => (int?)info?["gold"] == 0 && (int?)info?["tokens"] == 0 ? "COIN THIEF  NOTHING TO STEAL" : "COIN THIEF";

    public override void Pose(ref ReelPose pose, float t)
    {
        float up = Mathf.SmoothStep(0f, 1f, t / 0.3f), down = Mathf.SmoothStep(0f, 1f, (t - 1.35f) / 0.4f);
        float held = up * (1f - down);
        pose.Roll = 180f * up + 180f * down;
        pose.Move = new Vector3(Mathf.Sin(t * 23f) * 0.07f * held, (0.35f + Mathf.Abs(Mathf.Sin(t * 17f)) * 0.3f) * held, 0f);
        pose.Tint = new Color(0.55f, 0.5f, 0.4f);
        pose.TintAmount = 0.6f * held;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Mesh = PieceMesh.Disc;
        p.Shape = new Vector3(1f, 0.14f, 1f);
        p.Colour = PieceColor.Gold;
        p.Size = Random.Range(0.13f, 0.2f);
        p.From = centre + new Vector3(Random.Range(-0.5f, 0.5f), -0.2f, 0f);
        p.Velocity = new Vector3(Random.Range(-5.5f, -1.5f), Random.Range(-0.5f, 1.5f), Random.Range(-0.6f, 0.2f));
        p.Delay = Random.Range(0.3f, 1f);
        p.Gravity = 7f;
    }
}

public class CardLockLook : MiniBossLook
{
    public override Color Wash => new Color(0.35f, 0.45f, 0.7f);
    public override string Title(JObject info) => "CARD LOCK";

    private static readonly float[] Hits = { 0.61f };
    public override IReadOnlyList<float> Beats => Hits;

    public override void Pose(ref ReelPose pose, float t)
    {
        float clicks = Mathf.Clamp01((t - 0.1f) / 0.06f) * 0.5f + Mathf.Clamp01((t - 0.55f) / 0.06f) * 0.5f;
        float release = Mathf.SmoothStep(0f, 1f, (t - 1.45f) / 0.35f), held = clicks * (1f - release);
        float jolt = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.16f) * 8f) + Mathf.Max(0f, 1f - Mathf.Abs(t - 0.61f) * 8f);
        pose.Move = new Vector3(Mathf.Sin(t * 90f) * 0.08f * jolt, 0f, 0f);
        ReelAnim.Squash(ref pose, -0.22f * held);
        pose.Tint = new Color(0.45f, 0.55f, 0.75f);
        pose.TintAmount = 0.85f * held;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = PieceColor.Steel;
        p.Size = Random.Range(0.11f, 0.17f);
        p.Shape = new Vector3(1.4f, 0.8f, 0.8f);
        p.Gravity = 0f;
        p.From = centre + new Vector3(round.x * 2.4f, round.y * 1.5f, -0.2f);
        p.Velocity = new Vector3(-round.x * 3.2f, -round.y * 2f, 0f);
        p.Delay = i % 2 * 0.45f;
    }
}

public class SkullLook : MiniBossLook
{
    public override Color Wash => new Color(0.85f, 0.85f, 0.8f);
    public override string Title(JObject info) => "SKULL  " + (int?)info?["boxes"] + " MORE MINI BOSSES";

    public override void Pose(ref ReelPose pose, float t)
    {
        const float drop = 1.2f;
        if (t < drop)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / drop);
            pose.Move = new Vector3(Mathf.Sin(t * 65f) * 0.04f * u, 0.75f * u, 0f);
            pose.Euler = new Vector3(-12f * u, Mathf.Sin(t * 3f) * 20f * u, Mathf.Sin(t * 5f) * 7f * u);
            ReelAnim.Squash(ref pose, -0.08f * u);
        }
        else
        {
            float k = Mathf.Clamp01((t - drop) / (Duration - drop)), fall = Mathf.Clamp01(k * 5f);
            pose.Move = new Vector3(0f, 0.75f * (1f - fall * fall), 0f);
            ReelAnim.Squash(ref pose, k < 0.2f ? 0f : 0.4f * (1f - k) * Mathf.Cos((k - 0.2f) * 14f));
        }
        pose.Tint = new Color(1.7f, 1.75f, 1.6f);
        pose.TintAmount = Mathf.Clamp01((Duration - t) * 2f) * (0.35f + 0.35f * Mathf.Sin(t * 26f));
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = PieceColor.Cream;
        p.Shape = new Vector3(0.45f, 1.9f, 0.45f);
        p.Gravity = -1.2f;
        p.From = centre + new Vector3(Random.Range(-1.4f, 1.4f), -1.2f, Random.Range(-0.4f, 0f));
        p.Velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.8f), 0f);
        p.Delay = Random.Range(0f, 0.7f);
    }
}

public class PoisonLook : MiniBossLook
{
    public override float TitleAt => 0.9f;
    public override Color Wash => new Color(0.3f, 0.8f, 0.1f);
    public override string Title(JObject info) => "POISON  MORE DAMAGE  LESS HEAL";

    public override void Pose(ref ReelPose pose, float t)
    {
        float k = Mathf.Clamp01(t / Duration), decay = 1f - k;
        ReelAnim.Squash(ref pose, 0.3f * Mathf.Sin(t * 13f) * decay);
        pose.Move = new Vector3(Mathf.Sin(t * 5f) * 0.22f * decay, 0f, 0f);
        pose.Roll = Mathf.Sin(t * 6.5f) * 15f * decay;
        pose.Tint = new Color(0.45f, 1.8f, 0.2f);
        pose.TintAmount = Mathf.Clamp01(decay * 1.8f) * (0.65f + 0.2f * Mathf.Sin(t * 9f));
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Mesh = PieceMesh.Ball;
        p.Colour = PieceColor.Venom;
        p.Size = Random.Range(0.08f, 0.24f);
        p.Gravity = -2.2f;
        p.From = centre + new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(-0.8f, 0.4f), -0.2f);
        p.Velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 1.4f), Random.Range(-0.4f, 0f));
        p.Delay = Random.Range(0f, 0.8f);
    }
}
