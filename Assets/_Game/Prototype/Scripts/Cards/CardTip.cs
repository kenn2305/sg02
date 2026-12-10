using System.Collections.Generic;
using UnityEngine;

// The speech box beside a hovered card: its name and what it does, as written in the card's item definition on SaiServer.
public class CardTip
{
    private const float Depth = 4.5f;                           // distance from the camera: in front of everything in the scene
    private const float Width = 470f, Line = 36f, Letters = 24; // pixels of a 1920x1080 screen
    private const int Order = 1000;
    private static readonly Color Ink = new Color(0.96f, 0.93f, 0.85f);

    private readonly Camera cam;
    private readonly Transform root, paper, plate;
    private readonly ToyText title;
    private readonly List<ToyText> lines = new List<ToyText>();

    public CardTip(string name, Camera camera)
    {
        cam = camera;
        root = new GameObject(name).transform;
        // a strip of aged paper under the dark name plate the cards already use
        var white = Texture2D.whiteTexture;
        var sheet = CardCatalog.Add("Paper", root, null, Order - 3);
        sheet.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        sheet.color = new Color(0.56f, 0.48f, 0.33f);
        paper = sheet.transform;
        paper.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
        plate = CardCatalog.Add("Plate", root, "ui_plate", Order - 2).transform;
        title = new ToyText("TipTitle", root, 40f, Width - 60f, Order);
        root.gameObject.SetActive(false);
    }

    // card null: nothing is hovered
    public void Show(SpriteRenderer card, string name)
    {
        root.gameObject.SetActive(card != null);
        if (card == null) return;
        var text = CardCatalog.Wrap(CardCatalog.Description(name) ?? "...", (int)Letters);
        float height = 100f + Line * text.Count;
        while (lines.Count < text.Count) lines.Add(new ToyText("TipLine" + lines.Count, root, 30f, Width - 40f, Order));
        float top = height * 0.5f - 44f;
        title.Set(name, CardCatalog.Tint(name));
        title.Root.localPosition = new Vector3(0f, top, -1f);
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].Root.gameObject.SetActive(i < text.Count);
            if (i >= text.Count) continue;
            lines[i].Set(text[i], Ink);
            lines[i].Root.localPosition = new Vector3(0f, top - 52f - Line * i, -1f);
        }
        paper.localScale = new Vector3(Width + 22f, height + 22f, 1f);
        var shape = plate.GetComponent<SpriteRenderer>().sprite.bounds.size;
        plate.localScale = new Vector3(Width / shape.x, height / shape.y, 1f);
        Place(card.bounds, height);
    }

    // above the card when there is room, else beside it, on the side with more screen
    private void Place(Bounds card, float height)
    {
        float px = Screen.height / 1080f, w = Width * px * 0.5f, h = height * px * 0.5f, gap = 24f * px;
        Vector3 mid = cam.WorldToScreenPoint(card.center);
        float halfWide = cam.WorldToScreenPoint(card.center + Vector3.right * card.extents.x).x - mid.x;
        float halfHigh = cam.WorldToScreenPoint(card.center + Vector3.up * card.extents.y).y - mid.y;
        var at = new Vector2(mid.x, mid.y + halfHigh + gap + h);
        if (at.y + h > Screen.height)
        {
            float side = mid.x + halfWide + gap + w * 2f < Screen.width ? 1f : -1f;
            at = new Vector2(mid.x + side * (halfWide + gap + w), mid.y);
        }
        at.x = Mathf.Clamp(at.x, w, Screen.width - w);
        at.y = Mathf.Clamp(at.y, h, Screen.height - h);
        root.position = cam.ScreenToWorldPoint(new Vector3(at.x, at.y, Depth));
        root.rotation = cam.transform.rotation;
        root.localScale = Vector3.one * (2f * Depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080f);
    }
}
