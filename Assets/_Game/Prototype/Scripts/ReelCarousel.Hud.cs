using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// Everything written on the screen: messages, box names, running effects and the loading screen.
public partial class ReelCarousel
{
    readonly List<Toast> toasts = new();
    struct Toast { public string text; public Color color; public float at, life; }
    // the name above a special box: drawn as screen text, so a hopping box never moves it
    struct Label { public string text; public Color color; public Vector3 world; public float scale, alpha; }
    readonly List<Label> labels = new();

    void Say(string text, Color color, float life = 2.6f) => toasts.Add(new Toast { text = text, color = color, at = Time.unscaledTime, life = life });

    // "SOLVE BOX 1 AND 4", "SOLVE BOX 1, MINI BOSS AND BOSS"
    static string SolvedText(JArray solved)
    {
        // an empty Lua list arrives as {}, so anything that is not an array means no box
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

    void ShowReward(JObject info)
    {
        string head = (bool)info["super"] ? "SUPER " : "";
        string text;
        switch ((string)info["kind"])
        {
            case "gold": text = "+" + (int)info["gold"] + " GOLD"; break;
            case "pack": text = "CARD PACK +" + (int)info["gold"] + " GOLD"; break;
            case "heal": text = "+" + (int)info["hp"] + " HEALTH"; break;
            case "tokens": text = info["turns"] != null ? "+1 TOKEN EVERY STOP" : "+" + (int)info["tokens"] + " TOKENS"; break;
            default: text = SolvedText(info["solved"] as JArray); break;
        }
        Say(head + text, new Color(1f, 0.82f, 0.3f), 3.2f);
    }

    void ShowEffect(JObject e, bool boss)
    {
        string text;
        switch ((string)e["effect"])
        {
            case "sword": text = "SWORD  -" + -(int)e["hp"] + " HEALTH"; break;
            case "coin_thief": text = "COIN THIEF  -" + -(int)e["gold"] + " GOLD"; break;
            case "card_lock": text = "CARD LOCK  NO CARDS YET"; break;
            case "skull": text = "SKULL  " + (int)e["boxes"] + " MORE DEBUFF BOXES"; break;
            case "poison": text = "POISON  REROLLS COST GOLD"; break;
            case "red_sword": text = "RED SWORD  -" + -(int)e["hp"] + " HEALTH"; break;
            case "card_collector": text = "CARD COLLECTOR  -" + -(int)e["hp"] + " HEALTH"; break;
            default: text = "HAUNTED BOX  BOXES MAY ASK AGAIN"; break;
        }
        Say(text, boss ? new Color(1f, 0.3f, 0.25f) : new Color(0.85f, 0.55f, 1f), boss ? 4.2f : 3f);
        Shake(boss ? 1.3f : 0.6f, boss ? 0.16f : 0.07f);
    }

    void OnGUI()
    {
        if (Loading) { DrawLoading(); DrawGodMode(); return; }
        DrawMessages();
        DrawGodMode();
    }

    // text sizes follow the screen height
    static float Unit => Screen.height / 720f;

    // the name shown above a special box, with a colour that suits it; normal boxes have none
    static string NameOf(string kind, out Color color)
    {
        switch (kind)
        {
            case "debuff": color = new Color(0.78f, 0.45f, 1f); return "MINI BOSS";
            case "boss": color = new Color(1f, 0.3f, 0.25f); return "BOSS";
            case "special": color = new Color(1f, 0.82f, 0.3f); return "SPECIAL";
            case "super": color = new Color(1f, 0.45f, 0.75f); return "SUPER SPECIAL";
            default: color = Color.white; return null;
        }
    }

    // screen text goes dark with the scene while a level changes
    float Lit => 1f - board.Darkness;
    Color Dimmed(Color c) { c.a *= Lit; return c; }

    void DrawLabels()
    {
        foreach (var l in labels)
        {
            var sp = cam.WorldToScreenPoint(l.world);
            if (sp.z <= 0f) continue;
            var c = l.color;
            c.a = l.alpha * Lit;
            ToyFont.Draw(l.text, new Vector2(sp.x, Screen.height - sp.y), 30f * Unit * l.scale, c, Screen.height * 0.34f * l.scale);
        }
    }

    void DrawMessages()
    {
        DrawLabels();
        float cx = Screen.width * 0.5f, wide = Screen.width * 0.9f;
        var red = new Color(1f, 0.35f, 0.28f);
        if (changingLevel && Time.unscaledTime - diedAt < 6f)
            ToyFont.Draw("YOU DIED - BACK TO LEVEL 1", new Vector2(cx, Screen.height * 0.84f), 54f * Unit, red, wide);
        if (!PadOpen && client.Hp <= 0 && Count > 0)
            ToyFont.Draw("OUT OF HEALTH! TAP SKIP TO SURVIVE", new Vector2(cx, Screen.height * 0.74f), 34f * Unit, Dimmed(red), wide);
        for (int n = Mathf.Max(0, toasts.Count - 3); n < toasts.Count; n++)
        {
            var t = toasts[n];
            float age = Time.unscaledTime - t.at, fade = Mathf.Clamp01((t.life - age) / 0.5f);
            var col = t.color;
            col.a = fade * Lit;
            float y = Screen.height * 0.62f - (toasts.Count - 1 - n) * 44f * Unit - Mathf.Min(age, 0.3f) * 20f * Unit;
            ToyFont.Draw(t.text, new Vector2(cx, y), 40f * Unit, col, wide);
        }
        if (!PadOpen)
        {
            // effects the player is under, below the health board
            float sy = Screen.height * 0.37f, step = 30f * Unit, sx = Screen.width * 0.1f;
            if (client.Poison > 0) { ToyFont.Draw("POISON " + client.Poison, new Vector2(sx, sy), 24f * Unit, Dimmed(new Color(0.6f, 0.95f, 0.3f))); sy += step; }
            if (client.Haunted > 0) { ToyFont.Draw("HAUNTED " + client.Haunted,new Vector2(sx, sy), 24f * Unit, Dimmed(new Color(0.8f, 0.5f, 1f))); sy += step; }
            if (client.Rain > 0) ToyFont.Draw("RAIN " + client.Rain, new Vector2(sx, sy), 24f * Unit, Dimmed(new Color(1f, 0.82f, 0.3f)));
        }
        if (client.Offline && !PadOpen)
            ToyFont.Draw("OFFLINE", new Vector2(56f * Unit, Screen.height - 20f * Unit), 22f * Unit, Dimmed(new Color(0.75f, 0.7f, 0.6f)));
    }

    void DrawLoading()
    {
        var old = GUI.color;
        GUI.color = background;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f, wide = Screen.width * 0.9f;
        var gold = new Color(1f, 0.82f, 0.3f);
        string dots = new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
        string title = client.Ready && client.Level > 0 ? "LOADING LEVEL " + client.Level : "LOADING";
        ToyFont.Draw(title, new Vector2(cx, cy - 50f * Unit), 60f * Unit, gold, wide);

        bool failed = waitingStart && !client.Waiting;
        if (!failed)
        {
            ToyFont.Draw("BUILDING REELS" + dots, new Vector2(cx, cy + 20f * Unit), 30f * Unit, Color.white, wide);
            return;
        }

        string msg = client.Ready ? "COULD NOT REACH THE SERVER" : "NOT LOGGED IN: START FROM THE LOGIN SCENE";
        ToyFont.Draw(msg, new Vector2(cx, cy + 20f * Unit), 30f * Unit, Color.white, wide);
        if (client.Ready && ToyFont.Button(new Rect(cx - 110f * Unit, cy + 60f * Unit, 220f * Unit, 54f * Unit), "RETRY", gold))
            client.ContinueToNextLevel();
    }
}
