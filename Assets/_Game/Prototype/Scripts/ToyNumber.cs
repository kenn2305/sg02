using System.Collections.Generic;
using UnityEngine;

// A number written with the hand drawn toy digits.
public class ToyNumber
{
    const string Glyphs = "0123456789/.";
    static readonly Dictionary<Texture2D, Sprite[]> sheets = new Dictionary<Texture2D, Sprite[]>();

    public readonly Transform root;
    readonly Sprite[] sprites;
    readonly float height, maxWidth;
    readonly int order;
    readonly List<SpriteRenderer> chars = new List<SpriteRenderer>();
    Color color = Color.white;
    string text;

    // sheet: the glyphs 0123456789/. side by side in equal cells
    public ToyNumber(string name, Texture2D sheet, Transform parent, float height, float maxWidth, int sortingOrder = 0)
    {
        if (!sheets.TryGetValue(sheet, out sprites) || sprites[0] == null)
        {
            int cell = sheet.width / Glyphs.Length;
            sprites = new Sprite[Glyphs.Length];
            for (int i = 0; i < sprites.Length; i++)
                sprites[i] = Sprite.Create(sheet, new Rect(i * cell, 0, cell, sheet.height), new Vector2(0.5f, 0.5f), sheet.height);
            sheets[sheet] = sprites;
        }
        this.height = height;
        this.maxWidth = maxWidth;
        order = sortingOrder;
        root = new GameObject(name).transform;
        root.SetParent(parent, false);
    }

    // returns true when the shown text changed
    public bool Set(string value, Color tint)
    {
        if (value == text && tint == color) return false;
        bool changed = value != text;
        text = value;
        color = tint;

        // long numbers shrink so they never spill over
        float advance = 0.58f * height;
        float fit = Mathf.Min(1f, maxWidth / Mathf.Max(0.01f, advance * value.Length));
        while (chars.Count < value.Length)
        {
            var r = new GameObject("Char").AddComponent<SpriteRenderer>();
            r.transform.SetParent(root, false);
            chars.Add(r);
        }
        for (int i = 0; i < chars.Count; i++)
        {
            bool used = i < value.Length;
            chars[i].gameObject.SetActive(used);
            if (!used) continue;
            chars[i].sprite = sprites[Glyphs.IndexOf(value[i])];
            chars[i].color = tint;
            chars[i].sortingOrder = order + i;
            chars[i].transform.localPosition = new Vector3((i - (value.Length - 1) * 0.5f) * advance * fit, i % 2 == 0 ? 0.012f : -0.012f, -0.001f * i);
            chars[i].transform.localScale = Vector3.one * (height * fit);
        }
        return changed;
    }
}
