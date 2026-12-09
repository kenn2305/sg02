using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class RedSwordLook : BossLook
{
    private static readonly float[] Hits = { 0.15f, 0.6f };
    public override IReadOnlyList<float> Beats => Hits;
    public override Color Wash => new Color(0.9f, 0.05f, 0.05f);
    public override string Title(JObject info) => "RED SWORD";

    public override void Overlay(float t, float lit)
    {
        ScreenCut.Draw(t, -28f, lit);
        ScreenCut.Draw(t - 0.45f, 28f, lit);
    }

    public override void Pose(ref ReelPose pose, float t)
    {
        float first = Mathf.Clamp01((t - 0.15f) / 0.08f), second = Mathf.Clamp01((t - 0.6f) / 0.08f);
        float back = 1f - Mathf.SmoothStep(0f, 1f, (t - 1.4f) / 0.7f);
        pose.Move = new Vector3((0.9f * first - 1.8f * second) * back, -0.2f * first * back, 0f);
        pose.Roll = (-34f * first + 70f * second) * back;
        ReelAnim.Squash(ref pose, 0.18f * second * back);
        pose.Tint = ReelAnim.Red;
        pose.TintAmount = first * ReelAnim.Ending(t, Span);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Shape = new Vector3(3.4f, 0.3f, 0.3f);
        p.Colour = i % 5 == 0 ? PieceColor.Cream : PieceColor.Red;
        float side = i % 2 == 0 ? 1f : -1f, cut = Random.Range(-1.5f, 1.5f);
        p.From = centre + new Vector3(cut, cut * 0.7f * side, -0.3f);
        p.Velocity = new Vector3(Random.Range(2f, 6f) * side, Random.Range(-1f, 3f), Random.Range(-1f, 0f));
        p.Delay = i % 2 == 0 ? 0.15f : 0.6f;
        p.Still = true;
        p.Tilt = 35f * side;
    }
}

public class CardCollectorLook : BossLook
{
    private static readonly float[] Hits = { 1.42f };
    public override IReadOnlyList<float> Beats => Hits;
    public override Color Wash => new Color(0.45f, 0f, 0.25f);
    public override string Title(JObject info) => "CARD COLLECTOR";

    public override void Pose(ref ReelPose pose, float t)
    {
        const float away = 1.2f;
        if (t < away)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / away);
            pose.Move = new Vector3(0f, 0.5f * u, 2.2f * u);
            pose.Yaw = 900f * u * u;
            pose.Squash = Vector3.one * (1f - 0.45f * u);
        }
        else
        {
            float k = Mathf.Clamp01((t - away) / 0.22f);
            pose.Move = new Vector3(0f, 0.5f * (1f - k), 2.2f * (1f - k) - 0.5f * Mathf.Sin(Mathf.PI * k));
            pose.Squash = Vector3.one * (0.55f + 0.45f * k);
            if (k >= 1f) ReelAnim.Thud(ref pose, t - away - 0.22f);
        }
        pose.Tint = new Color(0.9f, 0.1f, 0.4f);
        pose.TintAmount = 0.75f * ReelAnim.Ending(t, Span);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Shape = new Vector3(1.4f, 2f, 0.12f);
        p.Colour = i % 3 == 0 ? PieceColor.Red : PieceColor.Cream;
        p.Size = 0.17f;
        p.Gravity = 0f;
        p.From = centre + new Vector3(i % 2 == 0 ? 3.6f : -3.6f, Random.Range(-1.5f, 1.8f), -0.2f);
        p.Velocity = (centre - p.From) * 1.5f;
        p.Delay = Random.Range(0f, 0.8f);
    }
}

public class HauntedLook : BossLook
{
    public override float TitleAt => 1.15f;
    public override Color Wash => new Color(0.35f, 0.4f, 0.95f);
    public override string Title(JObject info) => "HAUNTED BOX  REROLLS MAY CALL A BOSS";

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Span), step = Mathf.Floor(t * 6f);
        pose.Move = new Vector3((ReelAnim.Noise(step) - 0.5f) * 1.1f * left, (0.5f + 0.15f * Mathf.Sin(t * 4f)) * Mathf.Clamp01(t * 2f) * left, 0f);
        pose.Euler = new Vector3(0f, Mathf.Sin(t * 2.5f) * 35f * left, Mathf.Sin(t * 3.3f) * 14f * left);
        pose.Tint = new Color(1.1f, 1.4f, 2.4f);
        pose.TintAmount = (ReelAnim.Noise(step * 3f) > 0.45f ? 0.9f : 0.15f) * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Mesh = PieceMesh.Ball;
        p.Colour = PieceColor.Cream;
        p.Size = Random.Range(0.08f, 0.2f);
        p.Gravity = -0.6f;
        p.Shape = new Vector3(1f, 1.5f, 1f);
        p.From = centre + new Vector3(round.x * 1.6f, round.y * 0.9f, -0.3f);
        p.Velocity = new Vector3(-round.y * 1.6f, round.x * 1.1f, 0f);
        p.Delay = Random.Range(0f, 0.7f);
    }
}

public class ZombieLook : BossLook
{
    public override Color Wash => new Color(0.25f, 0.45f, 0.05f);
    public override string Title(JObject info) => "ZOMBIE  " + (int?)info?["boxes"] + " BOXES RISE AGAIN";

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Span), stride = t / 0.4f;
        float way = Mathf.Floor(stride) % 2f == 0f ? 1f : -1f, into = Mathf.SmoothStep(0f, 1f, (stride % 1f) * 2.5f);
        float lean = Mathf.Lerp(-way, way, into);
        pose.Move = new Vector3(0.35f * lean * left, 0.18f * Mathf.Sin(Mathf.PI * into) * left, -0.25f * left);
        pose.Euler = new Vector3(18f * left, 0f, 17f * lean * left);
        if (t > 1.3f) pose.Roll += Mathf.Sin(t * 70f) * 10f * left;
        pose.Tint = new Color(0.55f, 0.95f, 0.35f);
        pose.TintAmount = 0.8f * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = i % 3 == 0 ? PieceColor.Steel : i % 3 == 1 ? PieceColor.Green : PieceColor.Venom;
        p.Size = Random.Range(0.1f, 0.2f);
        p.From = centre + new Vector3(Random.Range(-1.3f, 1.3f), -1.3f, Random.Range(-0.5f, 0f));
        p.Velocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(3f, 7f), Random.Range(-0.8f, 0f));
        p.Delay = Random.Range(0f, 1.1f);
    }
}

public class ImposterLook : BossLook
{
    public override float TitleAt => 1.15f;
    private const float Torn = 1.7f;

    public override Color Wash => new Color(0.6f, 0f, 0f);
    public override string Title(JObject info) => "IMPOSTER  SOME SPECIALS ARE FAKE";

    public override void Overlay(float t, float lit)
    {
        if (t >= Torn) return;
        var old = GUI.color;
        int step = (int)(t * 15f);
        for (int i = 0; i < 5; i++)
        {
            float y = Mathf.Repeat(Mathf.Sin((step * 7 + i) * 91.7f) * 437.5f, 1f) * Screen.height;
            GUI.color = new Color(i % 2 == 0 ? 0.9f : 0f, 0f, 0f, 0.6f * lit);
            GUI.DrawTexture(new Rect(0f, y, Screen.width, (6f + i * 5f) * ScreenUnit.Value), Texture2D.whiteTexture);
        }
        GUI.color = old;
    }

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Span), step = Mathf.Floor(t * 15f);
        pose.Move = new Vector3((ReelAnim.Noise(step) - 0.5f) * 1.2f * left, (ReelAnim.Noise(step + 7f) - 0.5f) * 0.25f * left, 0f);
        ReelAnim.Squash(ref pose, (ReelAnim.Noise(step + 13f) - 0.5f) * 0.7f * left);
        pose.Yaw = ReelAnim.Noise(step + 29f) > 0.8f ? 180f * left : 0f;
        pose.Tint = ReelAnim.Noise(step + 3f) > 0.5f ? ReelAnim.Red : new Color(0.05f, 0.02f, 0.02f);
        pose.TintAmount = 0.9f * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = i % 4 == 0 ? PieceColor.Steel : PieceColor.Red;
        p.Shape = new Vector3(2f, 0.7f, 0.7f);
        p.Gravity = 0f;
        p.From = centre + new Vector3(Random.Range(-2f, 2f), Random.Range(-1.4f, 1.6f), -0.4f);
        p.Velocity = new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f);
        p.Delay = Random.Range(0f, 1.4f);
        p.Still = true;
    }
}

public class BetrayerLook : BossLook
{
    private const float Stab = 0.7f;

    public override float TitleAt => 1.1f;
    public override Color Wash => new Color(0.5f, 0.12f, 0f);
    public override Color TitleColor => new Color(0.95f, 0.45f, 0.2f);
    public override string Title(JObject info) => "BETRAYER  SPECIAL REWARDS WILL HURT";

    public override void Overlay(float t, float lit) => ScreenCut.Draw(t - Stab, -72f, lit);

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Span);
        if (t < Stab)
        {
            pose.Yaw = 25f * Mathf.Sin(t * 9f);
            pose.Move = new Vector3(0f, 0.08f * Mathf.Abs(Mathf.Sin(t * 9f)), 0f);
        }
        else
        {
            float hit = Mathf.Clamp01((t - Stab) / 0.1f), turn = Mathf.SmoothStep(0f, 1f, (t - Stab - 0.35f) / 0.5f);
            pose.Move = new Vector3((ReelAnim.Noise(Mathf.Floor(t * 30f)) - 0.5f) * 0.18f * left, -0.2f * hit * left, -0.9f * hit * (1f - turn));
            pose.Euler = new Vector3(28f * hit * (1f - turn), 360f * turn, -12f * hit * left);
            ReelAnim.Squash(ref pose, 0.25f * hit * (1f - turn));
        }
        pose.Tint = ReelAnim.Red;
        pose.TintAmount = Mathf.Clamp01((t - Stab) / 0.1f) * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        bool blade = i < 6;
        p.Colour = blade ? PieceColor.Steel : i % 4 == 0 ? PieceColor.Cream : PieceColor.Red;
        p.Shape = blade ? new Vector3(0.5f, 4f, 0.2f) : new Vector3(0.7f, 1.4f, 0.7f);
        p.Size = blade ? 0.22f : 0.1f;
        p.Gravity = blade ? 0f : 7f;
        p.From = centre + (blade ? new Vector3(1.5f + i * 0.06f, 2.2f, -0.5f) : new Vector3(0f, 0.2f, -0.5f));
        p.Velocity = blade ? new Vector3(-6f, -9f, 0f) : new Vector3(round.x * 4f, round.y * 3f + 1f, -0.5f);
        p.Delay = blade ? Stab - 0.25f : Stab;
        p.Still = blade;
        p.Tilt = blade ? -34f : 0f;
    }
}

public class BetrayedLook : BossLook
{
    private static readonly float[] Hits = { 0.3f, 0.55f, 0.8f };

    public override IReadOnlyList<float> Beats => Hits;
    public override float TitleAt => 0.15f;
    public override float Duration => 1.4f;
    public override float Life => 1.2f;
    public override Color Wash => new Color(0.7f, 0.05f, 0f);
    public override string Title(JObject info) => "BETRAYED!";

    public override void Overlay(float t, float lit)
    {
        ScreenCut.Draw(t - 0.15f, -62f, lit);
        ScreenCut.Draw(t - 0.32f, 62f, lit);
    }

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Duration), hit = Mathf.Clamp01((t - 0.15f) / 0.08f);
        pose.Move = new Vector3((ReelAnim.Noise(Mathf.Floor(t * 30f)) - 0.5f) * 0.5f * hit * left, -0.15f * hit * left, 0f);
        pose.Roll = -20f * hit * left;
        ReelAnim.Squash(ref pose, 0.22f * hit * left);
        pose.Tint = ReelAnim.Red;
        pose.TintAmount = hit * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = i % 3 == 0 ? PieceColor.Steel : PieceColor.Red;
        p.Shape = new Vector3(0.45f, 2.6f, 0.2f);
        p.Size = 0.13f;
        p.Gravity = 9f;
        float side = i % 2 == 0 ? 1f : -1f;
        p.From = centre + new Vector3(side * Random.Range(0f, 0.5f), Random.Range(-0.3f, 0.8f), -0.4f);
        p.Velocity = new Vector3(side * Random.Range(1.5f, 5f), Random.Range(0f, 4f), -0.3f);
        p.Delay = i % 2 == 0 ? 0.15f : 0.32f;
        p.Tilt = 40f * side;
    }
}
