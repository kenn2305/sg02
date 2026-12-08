using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public enum PieceMesh { Cube, Ball, Disc }

public static class PieceColor
{
    public const int Red = 0, Gold = 1, Blue = 2, Green = 3, Cream = 4, Steel = 5, Venom = 6;

    public static readonly Color[] All =
    {
        new Color(0.85f, 0.18f, 0.12f), new Color(1f, 0.78f, 0.15f), new Color(0.2f, 0.45f, 0.9f),
        new Color(0.3f, 0.7f, 0.25f), new Color(0.95f, 0.9f, 0.75f),
        new Color(0.45f, 0.5f, 0.62f), new Color(0.45f, 0.95f, 0.15f),
    };
}

public struct BurstPiece
{
    public PieceMesh Mesh { get; set; }
    public int Colour { get; set; }
    public float Size { get; set; }
    public float Gravity { get; set; }
    public float Delay { get; set; }
    public Vector3 Shape { get; set; }
    public Vector3 From { get; set; }
    public Vector3 Velocity { get; set; }
    public bool Still { get; set; }
    public float Tilt { get; set; }
}

public abstract class EffectLook
{
    public static readonly float[] Instant = { 0f };
    public static readonly float[] Spread = Every(0f, 0.12f, 4);

    public virtual IReadOnlyList<float> Beats => Instant;
    public virtual float TitleAt => 0f;
    public virtual float Duration => 1.8f;
    public virtual Color Wash => new Color(1f, 0.8f, 0.2f);
    public virtual bool Washes => true;
    public virtual Color TitleColor => new Color(1f, 0.82f, 0.3f);
    public virtual Vector2 Shake => Vector2.zero;
    public virtual int Pieces => 48;
    public virtual float Life => 1.6f;
    public virtual float PieceScale => 1.4f;
    public virtual float Fade(float progress) => Mathf.Clamp01((1f - progress) / 0.4f);

    public abstract void Pose(ref ReelPose pose, float t);

    public virtual void Shape(ref BurstPiece piece, int i, Vector3 centre, Vector3 round) { }

    public virtual string Title(JObject info) => null;

    public virtual void Overlay(float t, float lit) { }

    protected static float[] Every(float from, float step, int count)
    {
        var beats = new float[count];
        for (int i = 0; i < count; i++) beats[i] = from + step * i;
        return beats;
    }
}

public abstract class MiniBossLook : EffectLook
{
    public override Color TitleColor => new Color(0.85f, 0.55f, 1f);
    public override Vector2 Shake => new Vector2(0.6f, 0.07f);
}

public abstract class BossLook : EffectLook
{
    public const float Span = 2.3f;

    public override float Duration => Span;
    public override Color TitleColor => new Color(1f, 0.3f, 0.25f);
    public override Vector2 Shake => new Vector2(1.3f, 0.16f);
    public override float Life => 2.1f;
}

public abstract class RewardLook : EffectLook
{
    public override string Title(JObject info) => ((bool?)info?["super"] == true ? "SUPER " : "") + Reward(info);

    protected abstract string Reward(JObject info);
}
