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
        if ((string)info["kind"] == "imposter")
        {
            Say("IMPOSTER!  -" + -(int)info["gold"] + " GOLD  -" + -(int)info["hp"] + " HEALTH", new Color(1f, 0.3f, 0.25f), 4f);
            return;      // the screen shakes when the box bursts
        }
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
        string reward = (string)info["kind"] == "tokens" && info["turns"] != null ? "rain" : (string)info["kind"];
        Flash(reward, ColorOf(reward));
    }

    static Color ColorOf(string effect)
    {
        switch (effect)
        {
            case "sword": case "red_sword": return new Color(0.9f, 0.05f, 0.05f);
            case "coin_thief": return new Color(0.7f, 0.55f, 0.1f);
            case "card_lock": return new Color(0.35f, 0.45f, 0.7f);
            case "skull": return new Color(0.85f, 0.85f, 0.8f);
            case "poison": return new Color(0.3f, 0.8f, 0.1f);
            case "card_collector": return new Color(0.45f, 0f, 0.25f);
            case "haunted": return new Color(0.35f, 0.4f, 0.95f);
            case "zombie": return new Color(0.25f, 0.45f, 0.05f);
            case "imposter": return new Color(0.6f, 0f, 0f);
            case "heal": return new Color(0.2f, 0.85f, 0.4f);
            case "pack": case "complete": case "rain": return new Color(0.2f, 0.55f, 1f);
            default: return new Color(1f, 0.8f, 0.2f);
        }
    }

    // the colour that washes over the screen, and when it started
    Color flashColor;
    float flashAt = -100f, jackpotAt = -100f;
    string flashEffect;

    void Flash(string effect, Color color)
    {
        flashEffect = effect;
        flashColor = color;
        flashAt = Time.unscaledTime;
    }

    void DrawFlash()
    {
        float t = Time.unscaledTime - flashAt;
        if (t < 0.9f)
        {
            var old = GUI.color;
            var c = flashColor;
            c.a = 0.32f * (1f - t / 0.9f) * Lit;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (flashEffect == "sword") DrawCut(t, -28f);     // the cut across the screen
            if (flashEffect == "red_sword") { DrawCut(t, -28f); DrawCut(t - 0.45f, 28f); }
            GUI.color = old;
        }
        if (flashEffect == "imposter" && t < 1.7f)     // torn lines, as on a broken screen
        {
            var old = GUI.color;
            int step = (int)(t * 15f);
            for (int i = 0; i < 5; i++)
            {
                float y = Mathf.Repeat(Mathf.Sin((step * 7 + i) * 91.7f) * 437.5f, 1f) * Screen.height;
                GUI.color = new Color(i % 2 == 0 ? 0.9f : 0f, 0f, 0f, 0.6f * Lit);
                GUI.DrawTexture(new Rect(0f, y, Screen.width, (6f + i * 5f) * Unit), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
        float j = Time.unscaledTime - jackpotAt;
        if (j < 2.2f)
        {
            float size = 120f * Unit * Mathf.Min(1f, j * 6f) * (1f + 0.1f * Mathf.Sin(j * 18f));
            var gold = Color.Lerp(new Color(1f, 0.82f, 0.2f), Color.white, 0.5f + 0.5f * Mathf.Sin(j * 25f));
            gold.a = Mathf.Clamp01((2.2f - j) * 3f) * Lit;
            ToyFont.Draw("JACKPOT!", new Vector2(Screen.width * 0.5f, Screen.height * 0.34f), size, gold, Screen.width * 0.9f);
        }
    }

    void DrawCut(float t, float angle)
    {
        if (t < 0f || t >= 0.35f) return;
        var matrix = GUI.matrix;
        var middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        GUIUtility.RotateAroundPivot(angle, middle);
        float length = Screen.width * 1.2f * Mathf.Clamp01(t / 0.12f), thick = 22f * Unit * (1f - t / 0.35f);
        GUI.color = new Color(1f, 0.95f, 0.9f, Lit);
        GUI.DrawTexture(new Rect(middle.x - Screen.width * 0.6f, middle.y - thick * 0.5f, length, thick), Texture2D.whiteTexture);
        GUI.matrix = matrix;
    }

    void ShowEffect(JObject e, bool boss)
    {
        if ((string)e["effect"] == "win")
        {
            Say("+" + (int)e["paid"] + " GOLD  +" + (int)e["tokens"] + " TOKENS  +" + (int)e["hp"] + " HEALTH", new Color(1f, 0.82f, 0.3f), 3.6f);
            jackpotAt = Time.unscaledTime;
            Flash("win", new Color(1f, 0.8f, 0.2f));
            Shake(1.1f, 0.06f);
            return;
        }
        string text;
        switch ((string)e["effect"])
        {
            case "sword": text = "SWORD  -" + -(int)e["hp"] + " HEALTH"; break;
            case "coin_thief": text = "COIN THIEF  -" + -(int)e["gold"] + " GOLD"; break;
            case "card_lock": text = "CARD LOCK  NO CARDS YET"; break;
            case "skull": text = "SKULL  " + (int)e["boxes"] + " MORE MINI BOSSES"; break;
            case "poison": text = "POISON  REROLLS COST GOLD"; break;
            case "red_sword": text = "RED SWORD  -" + -(int)e["hp"] + " HEALTH"; break;
            case "card_collector": text = "CARD COLLECTOR  -" + -(int)e["hp"] + " HEALTH"; break;
            case "zombie": text = "ZOMBIE  " + (int)e["boxes"] + " MORE MINI BOSSES"; break;
            case "imposter": text = "IMPOSTER  SOME SPECIALS ARE FAKE"; break;
            default: text = "HAUNTED BOX  REROLLS MAY CALL A BOSS"; break;
        }
        Say(text, boss ? new Color(1f, 0.3f, 0.25f) : new Color(0.85f, 0.55f, 1f), boss ? 4.2f : 3f);
        Shake(boss ? 1.3f : 0.6f, boss ? 0.16f : 0.07f);
        string name = (string)e["effect"];
        Flash(name, ColorOf(name));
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
        DrawFlash();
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
            if (client.Imposter > 0) { ToyFont.Draw("IMPOSTER " + client.Imposter, new Vector2(sx, sy), 24f * Unit, Dimmed(new Color(1f, 0.35f, 0.28f))); sy += step; }
            if (client.Rain > 0) ToyFont.Draw("RAIN " + client.Rain, new Vector2(sx, sy), 24f * Unit, Dimmed(new Color(1f, 0.82f, 0.3f)));
        }
        // testing: boxes of each kind, left / in the level (editor and development builds)
        if (!PadOpen && !changingLevel && Count > 0 && GodAllowed)
        {
            float by = Screen.height * 0.27f;
            foreach (var line in BoxCounts(client.ReelCount, client.Kinds, client.Done))
            {
                ToyFont.Draw(line, new Vector2(Screen.width * 0.9f, by), 22f * Unit, Dimmed(new Color(0.9f, 0.85f, 0.7f)));
                by += 28f * Unit;
            }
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
