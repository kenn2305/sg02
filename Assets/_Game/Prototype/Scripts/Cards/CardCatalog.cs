using System;
using System.Collections.Generic;
using UnityEngine;

// The 22 skill cards of card-system.md: rarity, shop prices and picture. Stat cards are not sold yet (no effects).
public static class CardCatalog
{
    public const int Slots = 5, ShopCards = 3, RerollGoldFloor = 0;
    public const double RareShare = 0.2;      // not fixed by the rules: "common cards show up densely"

    public static readonly string[] Common = { "SANDMAN", "TOOTH FAIRY", "BLOODY MARY", "KUCHISAKE-ONNA", "BABAU", "BABA YAGA", "PIED PIPER", "GREMLIN", "BANSHEE" };
    public static readonly string[] Rare = { "ZASHIKI-WARASHI", "DOPPELGANGER", "CHANGELING", "HYAKUME", "BUGBEAR", "HITORI KAKURENBO", "BLOODY BONES", "KOSCHEI", "KITSUNE" };
    public static readonly string[] Legendary = { "HANAKO-SAN", "JOROGUMO", "KRAMPUS", "RUMPELSTILTSKIN" };      // Super pack only

    public static int Price(string card) => Array.IndexOf(Rare, card) >= 0 ? 7 : 3;
    public static int SellValue(string card) => Array.IndexOf(Legendary, card) >= 0 ? 20 : Array.IndexOf(Rare, card) >= 0 ? 5 : 1;

    private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    // A picture from Resources/Cards, one unit tall
    public static Sprite Picture(string name)
    {
        if (sprites.TryGetValue(name, out var sprite) && sprite != null) return sprite;
        var tex = Resources.Load<Texture2D>("Cards/" + name);
        if (tex == null) return null;
        sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.height);
        return sprites[name] = sprite;
    }

    public static Color Tint(string card) =>
        Array.IndexOf(Legendary, card) >= 0 ? new Color(1f, 0.82f, 0.28f)
        : Array.IndexOf(Rare, card) >= 0 ? new Color(0.55f, 0.75f, 1f) : new Color(1f, 0.9f, 0.65f);

    // The card's item definition on SaiServer, e.g. card_tooth_fairy: edit its description on the dashboard to change what the game says
    public static string Code(string card) => "card_" + card.ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

    private static readonly Dictionary<string, string> texts = new Dictionary<string, string>();
    private static readonly HashSet<string> asked = new HashSet<string>();

    private static bool preloaded;

    // every card's text in one request, so that the first hover already has it
    public static void Preload()
    {
        if (preloaded || !ServerTransport.LoggedIn) return;
        preloaded = true;
        var server = SaiGame.Services.SaiServer.Instance;
        server.StartCoroutine(server.GetRequest($"/api/v1/games/{server.GameId}/items?limit=100", reply =>
        {
            var by = new Dictionary<string, string>();
            foreach (var item in Newtonsoft.Json.Linq.JObject.Parse(reply)["items"])
                by[(string)item["item_code"]] = (string)item["description"];
            // shortcut: one page of 100 items; a card past it is still fetched alone on hover
            foreach (var group in new[] { Common, Rare, Legendary })
                foreach (var card in group)
                    if (by.TryGetValue(Code(card), out var text)) texts[card] = text;
        }, _ => preloaded = false));
    }

    // null until it has arrived, and offline
    public static string Description(string card)
    {
        if (texts.TryGetValue(card, out var text)) return text;
        if (!ServerTransport.LoggedIn || !asked.Add(card)) return null;
        var definitions = SaiGame.Services.SaiServer.Instance.ItemDefinitions;
        if (definitions != null) definitions.FetchByCode(Code(card), d => texts[card] = d.description, _ => asked.Remove(card));
        return null;
    }

    // Lines of at most this many letters, broken between words
    public static List<string> Wrap(string text, int letters)
    {
        var lines = new List<string>();
        foreach (var word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int last = lines.Count - 1;
            if (last >= 0 && lines[last].Length + 1 + word.Length <= letters) lines[last] += " " + word;
            else lines.Add(word);
        }
        return lines;
    }

    public static SpriteRenderer Add(string name, Transform parent, string picture = null, int order = 0)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(parent, false);
        if (picture != null) r.sprite = Picture(picture);
        r.sortingOrder = order;
        return r;
    }
}
