using System.Collections.Generic;
using UnityEngine;

public class Toasts
{
    private const int Capacity = 16;
    private const int Lanes = 3;
    private const float FadeFrom = 0.6f;

    private sealed class Toast
    {
        private readonly string text;
        private readonly TextStyle style;
        private readonly Color color;
        private readonly float born;

        public Toast(string text, TextStyle style, Color color, int lane)
        {
            this.text = text;
            this.style = style;
            this.color = color;
            Lane = lane;
            born = Time.unscaledTime;
        }

        public int Lane { get; }
        public bool Expired => Age >= style.Life;
        private float Age => Time.unscaledTime - born;

        public bool Uses(TextStyle other) => style == other;

        public void Draw(float lit)
        {
            float u = Mathf.Clamp01(Age / style.Life);
            float unit = ScreenUnit.Value;
            float alpha = (1f - Mathf.Clamp01((u - FadeFrom) / (1f - FadeFrom))) * lit;
            var at = new Vector2(Screen.width * style.Origin.x, Screen.height * style.Origin.y - (Lane % Lanes) * style.Stack * unit)
                     + style.Path(u) * unit;
            float height = style.Size * style.Scale(u) * unit;
            ToyFont.Draw(text, at + Vector2.one * (3f * unit), height, new Color(0f, 0f, 0f, alpha), Screen.width * 0.9f);
            ToyFont.Draw(text, at, height, new Color(color.r, color.g, color.b, alpha), Screen.width * 0.9f);
        }
    }

    private readonly List<Toast> toasts = new();

    public void Say(string text, TextStyle style) => Say(text, style, style.Color);

    public void Say(string text, TextStyle style, Color color)
    {
        if (toasts.Count >= Capacity) toasts.RemoveAt(0);
        int lane = 0;
        while (toasts.Exists(toast => toast.Uses(style) && toast.Lane == lane)) lane++;
        toasts.Add(new Toast(text, style, color, lane));
    }

    public void Clear() => toasts.Clear();

    public void Prune() => toasts.RemoveAll(toast => toast.Expired);

    public void Draw(float lit)
    {
        foreach (var toast in toasts) toast.Draw(lit);
    }
}
