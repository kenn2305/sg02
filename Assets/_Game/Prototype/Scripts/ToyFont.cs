using UnityEngine;

// Screen text in the daubed toy lettering, for the few messages drawn with IMGUI.
public static class ToyFont
{
    const string Glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/.:!?-+%,";
    const int Columns = 10;
    const float Advance = 0.58f, Aspect = 0.8f;

    // set once by the game with the letter sheet
    public static Texture2D Sheet;

    public static float Width(string text, float height) => text.Length * height * Advance;

    // centre: middle of the line, in GUI coordinates
    public static void Draw(string text, Vector2 centre, float height, Color colour, float maxWidth = float.MaxValue)
    {
        if (Sheet == null || string.IsNullOrEmpty(text)) return;
        if (Width(text, height) > maxWidth) height = maxWidth / (text.Length * Advance);

        int rows = (Glyphs.Length + Columns - 1) / Columns;
        var old = GUI.color;
        GUI.color = colour;
        float x = centre.x - Width(text, height) * 0.5f + height * Advance * 0.5f;
        for (int i = 0; i < text.Length; i++, x += height * Advance)
        {
            int index = Glyphs.IndexOf(char.ToUpperInvariant(text[i]));
            if (index < 0) continue;
            var rect = new Rect(x - height * Aspect * 0.5f, centre.y - height * 0.5f + (i % 2 == 0 ? 1f : -1f) * height * 0.02f,
                                height * Aspect, height);
            var uv = new Rect((index % Columns) / (float)Columns, 1f - (index / Columns + 1) / (float)rows, 1f / Columns, 1f / rows);
            GUI.DrawTextureWithTexCoords(rect, Sheet, uv);
        }
        GUI.color = old;
    }

    // a painted label on a dark scrap that acts as a button
    public static bool Button(Rect area, string text, Color colour)
    {
        var old = GUI.color;
        bool over = area.Contains(Event.current.mousePosition);
        GUI.color = over ? new Color(0.32f, 0.22f, 0.12f, 0.95f) : new Color(0.16f, 0.11f, 0.08f, 0.9f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = old;
        Draw(text, area.center, area.height * 0.72f, colour, area.width - 12f);
        return GUI.Button(area, GUIContent.none, GUIStyle.none);
    }
}
