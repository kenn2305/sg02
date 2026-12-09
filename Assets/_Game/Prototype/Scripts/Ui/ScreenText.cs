using System.Collections.Generic;
using UnityEngine;

public readonly struct BoxLabel
{
    public BoxLabel(string text, Color color, Vector3 world, float scale, float alpha)
    {
        Text = text;
        Color = color;
        World = world;
        Scale = scale;
        Alpha = alpha;
    }

    public string Text { get; }
    public Color Color { get; }
    public Vector3 World { get; }
    public float Scale { get; }
    public float Alpha { get; }
}

public class ScreenText
{
    private static readonly Color Red = new Color(1f, 0.35f, 0.28f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

    private readonly Camera cam;
    private float lit = 1f;

    public List<BoxLabel> Labels { get; } = new();

    public ScreenText(Camera cam) => this.cam = cam;

    public void SetLight(float light) => lit = light;

    private Color Dimmed(Color c)
    {
        c.a *= lit;
        return c;
    }

    public void DrawLabels()
    {
        foreach (var label in Labels)
        {
            var at = cam.WorldToScreenPoint(label.World);
            if (at.z <= 0f) continue;
            var color = label.Color;
            color.a = label.Alpha * lit;
            ToyFont.Draw(label.Text, new Vector2(at.x, Screen.height - at.y), 30f * ScreenUnit.Value * label.Scale, color, Screen.height * 0.34f * label.Scale);
        }
    }

    public void DrawDied() =>
        ToyFont.Draw("YOU DIED - BACK TO LEVEL 1", new Vector2(Screen.width * 0.5f, Screen.height * 0.84f), 54f * ScreenUnit.Value, Red, Screen.width * 0.9f);

    public void DrawOutOfHealth() =>
        ToyFont.Draw("OUT OF HEALTH! TAP SKIP TO SURVIVE", new Vector2(Screen.width * 0.5f, Screen.height * 0.77f), 34f * ScreenUnit.Value, Dimmed(Red), Screen.width * 0.9f);

    public void DrawCurses(DisplayStats stats)
    {
        float y = Screen.height * 0.37f;
        y = Curse("POISON", stats.Poison, new Color(0.6f, 0.95f, 0.3f), y);
        y = Curse("HAUNTED", stats.Haunted, new Color(0.8f, 0.5f, 1f), y);
        y = Curse("IMPOSTER", stats.Imposter, Red, y);
        y = Curse("BETRAYER", stats.Betrayer, new Color(0.95f, 0.45f, 0.2f), y);
        Curse("RAIN", stats.Rain, Gold, y);
    }

    private float Curse(string name, int turns, Color color, float y)
    {
        if (turns <= 0) return y;
        ToyFont.Draw(name + " " + turns, new Vector2(Screen.width * 0.1f, y), 24f * ScreenUnit.Value, Dimmed(color));
        return y + 30f * ScreenUnit.Value;
    }

    public void DrawCounts(string[] lines)
    {
        float y = Screen.height * 0.27f;
        foreach (var line in lines)
        {
            ToyFont.Draw(line, new Vector2(Screen.width * 0.9f, y), 22f * ScreenUnit.Value, Dimmed(new Color(0.9f, 0.85f, 0.7f)));
            y += 28f * ScreenUnit.Value;
        }
    }

    public void DrawOffline() =>
        ToyFont.Draw("OFFLINE", new Vector2(56f * ScreenUnit.Value, Screen.height - 20f * ScreenUnit.Value), 22f * ScreenUnit.Value, Dimmed(new Color(0.75f, 0.7f, 0.6f)));
}
