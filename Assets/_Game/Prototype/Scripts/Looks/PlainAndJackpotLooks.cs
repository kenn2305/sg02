using System.Collections.Generic;
using UnityEngine;

public class PlainLook : EffectLook
{
    private const float Span = 1.15f;

    public override float Duration => Span;
    public override bool Washes => false;
    public override int Pieces => 36;
    public override float Life => 1.3f;
    public override float PieceScale => 1f;
    public override float Fade(float progress) => 1f - Mathf.SmoothStep(0.6f, 1f, progress);

    public override void Pose(ref ReelPose pose, float t)
    {
        const float crouch = 0.12f, air = 0.5f;
        if (t < crouch)
        {
            ReelAnim.Squash(ref pose, 0.16f * Mathf.Sin(Mathf.PI * 0.5f * t / crouch));
        }
        else if (t < crouch + air)
        {
            float u = (t - crouch) / air, arc = 4f * u * (1f - u);
            pose.Move = new Vector3(0f, 0.55f * arc, -0.7f * arc);
            pose.Yaw = 360f * Mathf.SmoothStep(0f, 1f, u);
            ReelAnim.Squash(ref pose, Mathf.Lerp(0.16f, 0f, u * 4f) - 0.12f * arc);
        }
        else
        {
            float v = (t - crouch - air) / (Span - crouch - air);
            ReelAnim.Squash(ref pose, 0.18f * Mathf.Sin(v * Mathf.PI * 3f) * (1f - v));
        }
        pose.Tint = ReelAnim.Gold;
        pose.TintAmount = Mathf.Clamp01((1f - t / Span) * (0.75f + 0.25f * Mathf.Sin(t * 24f)));
    }
}

public class JackpotLook : EffectLook
{
    private static readonly float[] Hits = Every(0.1f, 0.15f, 8);
    public override IReadOnlyList<float> Beats => Hits;
    private const float Span = 2.3f, Banner = 2.2f;

    public override float Duration => Span;
    public override Vector2 Shake => new Vector2(1.1f, 0.06f);
    public override int Pieces => 90;
    public override float Life => 2.4f;

    public override void Pose(ref ReelPose pose, float t)
    {
        const float charge = 0.45f, air = 0.9f;
        if (t < charge)
        {
            float u = t / charge;
            pose.Move = new Vector3(Mathf.Sin(t * 80f) * 0.09f * u, 0f, 0f);
            ReelAnim.Squash(ref pose, 0.24f * u);
        }
        else if (t < charge + air)
        {
            float u = (t - charge) / air, arc = Mathf.Sin(Mathf.PI * u);
            pose.Move = new Vector3(0f, 0.8f * arc, -1.1f * arc);
            pose.Yaw = 720f * Mathf.SmoothStep(0f, 1f, u);
            pose.Squash = Vector3.one * (1f + 0.22f * arc);
        }
        else
        {
            float v = Mathf.Clamp01((t - charge - air) / (Span - charge - air));
            ReelAnim.Squash(ref pose, 0.36f * Mathf.Cos(v * Mathf.PI * 5f) * (1f - v) * (1f - v));
            pose.Roll = Mathf.Sin(v * Mathf.PI * 6f) * 9f * (1f - v);
        }
        pose.Tint = ReelAnim.Gold;
        pose.TintAmount = Mathf.Clamp01((1f - t / Span) * 1.6f) * (0.6f + 0.4f * Mathf.Sign(Mathf.Sin(t * 22f)));
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Mesh = PieceMesh.Disc;
        p.Shape = new Vector3(1f, 0.14f, 1f);
        p.Size = Random.Range(0.16f, 0.26f);
        p.Colour = i % 6 == 0 ? PieceColor.Cream : PieceColor.Gold;
        p.From = centre + new Vector3(Random.Range(-0.3f, 0.3f), 0.6f, 0f);
        p.Velocity = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(4.5f, 8f), Random.Range(-1.5f, 0.3f));
        p.Delay = Random.Range(0f, 1.1f);
    }

    public override void Overlay(float t, float lit)
    {
        if (t >= Banner) return;
        float size = 120f * ScreenUnit.Value * Mathf.Min(1f, t * 6f) * (1f + 0.1f * Mathf.Sin(t * 18f));
        var gold = Color.Lerp(new Color(1f, 0.82f, 0.2f), Color.white, 0.5f + 0.5f * Mathf.Sin(t * 25f));
        gold.a = Mathf.Clamp01((Banner - t) * 3f) * lit;
        ToyFont.Draw("JACKPOT!", new Vector2(Screen.width * 0.5f, Screen.height * 0.34f), size, gold, Screen.width * 0.9f);
    }
}
