using System.Collections.Generic;
using UnityEngine;

// Letters and digits as world-space sprites cut from the same chalk sheet ToyFont draws on screen.
public class ToyText
{
    private const string Glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/.:!?-+%,";
    private const int Columns = 10;
    private static Sprite[] sprites;

    public Transform Root { get; }
    private readonly float height, maxWidth;
    private readonly int order;
    private readonly List<SpriteRenderer> chars = new List<SpriteRenderer>(), ghosts = new List<SpriteRenderer>();
    private string text;
    private Color color = Color.white;

    public ToyText(string name, Transform parent, float height, float maxWidth, int sortingOrder = 0)
    {
        this.height = height;
        this.maxWidth = maxWidth;
        order = sortingOrder;
        Root = new GameObject(name).transform;
        Root.SetParent(parent, false);
        if (sprites != null && sprites[0] != null) return;
        var sheet = ToyFont.Sheet;
        int rows = (Glyphs.Length + Columns - 1) / Columns;
        float cw = sheet.width / (float)Columns, ch = sheet.height / (float)rows;
        sprites = new Sprite[Glyphs.Length];
        for (int i = 0; i < sprites.Length; i++)
            sprites[i] = Sprite.Create(sheet, new Rect((i % Columns) * cw, sheet.height - (i / Columns + 1) * ch, cw, ch), new Vector2(0.5f, 0.5f), ch);
    }

    public void Set(string value, Color tint)
    {
        if (value == text && tint == color) return;
        text = value;
        color = tint;
        float advance = 0.58f * height;
        float fit = Mathf.Min(1f, maxWidth / Mathf.Max(0.01f, advance * value.Length));
        while (chars.Count < value.Length)
        {
            var r = new GameObject("Char").AddComponent<SpriteRenderer>();
            r.transform.SetParent(Root, false);
            chars.Add(r);
        }
        while (ghosts.Count < chars.Count)
        {
            var g = new GameObject("Smudge").AddComponent<SpriteRenderer>();
            g.transform.SetParent(chars[ghosts.Count].transform, false);
            ghosts.Add(g);
        }
        // chalk: a little paler than the paint colours, every letter slightly off its line and angle, with a faint smeared second stroke behind it
        var chalk = Color.Lerp(tint, new Color(0.96f, 0.93f, 0.85f), 0.3f);
        for (int i = 0; i < chars.Count; i++)
        {
            int glyph = i < value.Length ? Glyphs.IndexOf(char.ToUpperInvariant(value[i])) : -1;
            chars[i].gameObject.SetActive(glyph >= 0);
            if (glyph < 0) continue;
            float wobble = Mathf.Sin(i * 12.9898f + value.Length * 4.1f);       // stable pseudo-random in [-1, 1]
            float wobble2 = Mathf.Sin(i * 78.233f + 1.7f);
            chars[i].sprite = ghosts[i].sprite = sprites[glyph];
            chalk.a = 0.9f;
            chars[i].color = chalk;
            chalk.a = 0.3f;
            ghosts[i].color = chalk;
            chars[i].sortingOrder = order + i * 2;
            ghosts[i].sortingOrder = order + i * 2 - 1;
            ghosts[i].transform.localPosition = new Vector3(0.025f, -0.02f, 0f);
            ghosts[i].transform.localRotation = Quaternion.Euler(0f, 0f, 3f * wobble2);
            ghosts[i].transform.localScale = Vector3.one * 1.04f;
            chars[i].transform.localPosition = new Vector3((i - (value.Length - 1) * 0.5f) * advance * fit, (0.05f * wobble2) * height * fit, -0.001f * i);
            chars[i].transform.localRotation = Quaternion.Euler(0f, 0f, 5f * wobble);
            chars[i].transform.localScale = Vector3.one * (height * fit * (1f + 0.06f * wobble2));
        }
    }
}
