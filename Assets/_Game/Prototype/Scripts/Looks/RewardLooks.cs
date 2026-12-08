using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class GoldLook : RewardLook
{
    private static readonly float[] Hits = Every(0.45f, 0.1f, 8);
    public override IReadOnlyList<float> Beats => Hits;
    protected override string Reward(JObject info) => "GOLD";

    public override void Pose(ref ReelPose pose, float t)
    {
        float u = Mathf.Clamp01(t / 1.1f), hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
        pose.Move = new Vector3(0f, 0.45f * hop, -0.35f * hop);
        ReelAnim.Squash(ref pose, 0.2f * (1f - hop) * (1f - u));
        pose.Tint = ReelAnim.Gold;
        pose.TintAmount = ReelAnim.Ending(t, Duration) * (0.6f + 0.4f * Mathf.Sin(t * 20f));
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Mesh = PieceMesh.Disc;
        p.Shape = new Vector3(1f, 0.14f, 1f);
        p.Colour = PieceColor.Gold;
        p.Size = Random.Range(0.15f, 0.24f);
        p.Gravity = 9f;
        p.From = centre + new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(2f, 2.8f), -0.3f);
        p.Velocity = new Vector3(0f, Random.Range(-1.5f, 0f), 0f);
        p.Delay = Random.Range(0f, 0.6f);
    }
}

public class PackLook : RewardLook
{
    private static readonly float[] Hits = Every(0.15f, 0.18f, 4);
    public override IReadOnlyList<float> Beats => Hits;
    public override Color Wash => new Color(0.2f, 0.55f, 1f);
    protected override string Reward(JObject info) => "CARD PACK";

    public override void Pose(ref ReelPose pose, float t)
    {
        float u = Mathf.SmoothStep(0f, 1f, t / 0.7f), arc = Mathf.Sin(Mathf.PI * u);
        pose.Yaw = 360f * u;
        pose.Move = new Vector3(0f, 0.35f * arc, -0.8f * arc);
        pose.Squash = Vector3.one * (1f + 0.15f * arc);
        pose.Tint = new Color(1.2f, 1.4f, 2f);
        pose.TintAmount = 0.7f * ReelAnim.Ending(t, Duration);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Shape = new Vector3(1.4f, 2f, 0.12f);
        p.Colour = i % 3 == 0 ? PieceColor.Blue : i % 3 == 1 ? PieceColor.Red : PieceColor.Cream;
        p.Size = 0.16f;
        p.Gravity = 3f;
        float fan = Mathf.PI * (i % 12) / 11f;
        p.Velocity = new Vector3(Mathf.Cos(fan) * 3.4f, Mathf.Sin(fan) * 3f + 0.6f, -0.3f);
        p.From = centre + new Vector3(0f, 0.3f, -0.3f);
        p.Delay = i / 12 * 0.18f;
    }
}

public class HealLook : RewardLook
{
    private static readonly float[] Hits = { 0.22f, 0.52f, 1.02f, 1.32f };
    public override IReadOnlyList<float> Beats => Hits;
    private Vector3 pair;

    public override Color Wash => new Color(0.2f, 0.85f, 0.4f);
    protected override string Reward(JObject info) => (int?)info?["hp"] == 0 ? "HEALTH ALREADY FULL" : "HEALTH BOOST";

    public override void Pose(ref ReelPose pose, float t)
    {
        float beat = Beat(t, 0.1f) + 0.7f * Beat(t, 0.4f) + Beat(t, 0.9f) + 0.7f * Beat(t, 1.2f);
        pose.Squash = Vector3.one * (1f + 0.17f * beat);
        pose.Tint = new Color(2f, 0.8f, 1.1f);
        pose.TintAmount = Mathf.Clamp01(0.25f + beat * 0.6f) * ReelAnim.Ending(t, Duration);
    }

    private static float Beat(float t, float at) => t < at || t > at + 0.25f ? 0f : Mathf.Sin((t - at) / 0.25f * Mathf.PI);

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        if (i % 2 == 0) pair = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(-1f, 0.6f), Random.Range(0.6f, 1.6f));
        p.Colour = PieceColor.Green;
        p.Size = 0.12f;
        p.Gravity = -0.8f;
        p.Shape = i % 2 == 0 ? new Vector3(2.2f, 0.65f, 0.65f) : new Vector3(0.65f, 2.2f, 0.65f);
        p.From = centre + new Vector3(pair.x, pair.y, -0.4f);
        p.Velocity = new Vector3(0f, pair.z, 0f);
        p.Delay = i / 2 * 0.025f;
        p.Still = true;
    }
}

public class TokensLook : RewardLook
{
    private static readonly float[] Hits = Every(0.14f, 0.28f, 3);
    public override IReadOnlyList<float> Beats => Hits;
    protected override string Reward(JObject info) => "TOKENS";

    public override void Pose(ref ReelPose pose, float t)
    {
        float u = t / 0.28f, hop = u < 3f ? Mathf.Sin(Mathf.PI * (u % 1f)) : 0f;
        pose.Move = new Vector3(0f, 0.3f * hop, 0f);
        pose.Roll = u < 3f ? (Mathf.Floor(u) - 1f) * 9f * hop : 0f;
        ReelAnim.Squash(ref pose, -0.1f * hop);
        pose.Tint = new Color(2.1f, 1.4f, 0.4f);
        pose.TintAmount = (0.3f + 0.6f * hop) * ReelAnim.Ending(t, Duration);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = PieceColor.Gold;
        p.Shape = new Vector3(0.9f, 1.4f, 0.5f);
        p.Size = 0.14f;
        p.Gravity = 0f;
        p.From = centre + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.5f, 0.8f), -0.3f);
        p.Velocity = new Vector3(Random.Range(-6.5f, -5f), Random.Range(2.8f, 3.8f), 0f);
        p.Delay = Random.Range(0f, 0.7f);
    }
}

public class CompleteLook : RewardLook
{
    public override Color Wash => new Color(0.2f, 0.55f, 1f);

    protected override string Reward(JObject info) => Solved(info?["solved"] as JArray);

    private static string Solved(JArray solved)
    {
        if (solved == null || solved.Count == 0) return "NO BOX LEFT TO SOLVE";
        var parts = new List<string>();
        int minis = 0, bosses = 0;
        foreach (var b in solved)
        {
            string kind = (string)b["kind"];
            if (kind == "debuff") minis++;
            else if (kind == "boss") bosses++;
            else parts.Add((parts.Count == 0 ? "BOX " : "") + (long)b["box"]);
        }
        if (minis > 0) parts.Add((minis > 1 ? minis + " " : "") + "MINI BOSS");
        if (bosses > 0) parts.Add((bosses > 1 ? bosses + " " : "") + "BOSS");
        string last = parts[parts.Count - 1];
        parts.RemoveAt(parts.Count - 1);
        return "SOLVE " + (parts.Count > 0 ? string.Join(", ", parts) + " AND " : "") + last;
    }

    public override void Pose(ref ReelPose pose, float t)
    {
        const float crouch = 0.25f;
        if (t < crouch) ReelAnim.Squash(ref pose, 0.35f * t / crouch);
        else
        {
            float u = Mathf.Clamp01((t - crouch) / 0.8f), arc = Mathf.Sin(Mathf.PI * u);
            pose.Move = new Vector3(0f, 0.3f * arc, -1f * arc);
            pose.Roll = -360f * Mathf.SmoothStep(0f, 1f, u);
            pose.Squash = Vector3.one * (1f + 0.2f * arc);
        }
        pose.Tint = new Color(0.5f, 1.4f, 2.6f);
        pose.TintAmount = 0.8f * ReelAnim.Ending(t, Duration);
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = i % 4 == 0 ? PieceColor.Cream : PieceColor.Blue;
        p.Size = 0.14f;
        p.Gravity = 0f;
        p.Shape = new Vector3(1.6f, 0.7f, 0.7f);
        p.From = centre + round * 0.7f;
        p.Velocity = new Vector3(round.x * 7f, round.y * 3.5f, 0f);
        p.Delay = i % 2 * 0.25f;
    }
}

public class RainLook : RewardLook
{
    public override Color Wash => new Color(0.2f, 0.55f, 1f);
    public override int Pieces => 90;
    protected override string Reward(JObject info) => "+1 TOKEN EVERY STOP";

    public override void Pose(ref ReelPose pose, float t)
    {
        float left = ReelAnim.Ending(t, Duration), swing = Mathf.Sin(t * 9f);
        pose.Move = new Vector3(0.3f * swing * left, 0.18f * Mathf.Abs(swing) * left, 0f);
        pose.Euler = new Vector3(0f, 25f * swing * left, -11f * swing * left);
        pose.Tint = new Color(0.9f, 1.5f, 2.4f);
        pose.TintAmount = 0.6f * left;
    }

    public override void Shape(ref BurstPiece p, int i, Vector3 centre, Vector3 round)
    {
        p.Colour = i % 4 == 0 ? PieceColor.Blue : PieceColor.Gold;
        p.Shape = new Vector3(0.45f, 1.8f, 0.45f);
        p.Size = 0.11f;
        p.Gravity = 6f;
        p.From = centre + new Vector3(Random.Range(-5f, 5f), Random.Range(2.5f, 3.5f), -0.3f);
        p.Velocity = new Vector3(0f, -3f, 0f);
        p.Delay = Random.Range(0f, 1f);
        p.Still = true;
    }
}
