using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// God mode: a debug panel (F1) to drive the game while testing.
// Editor and development builds only. It works offline and on the real server;
// on the server it stops working once reel_config.settings().debug is false.
public partial class ReelCarousel
{
    bool godOpen, autoCue, autoPlay, autoLevel;
    string levelInput = "", reelInput = "";
    float autoWait;
    Vector2 godScroll;
    float rateSlider = -1f, superSlider, sentRate, sentSuper;     // rateSlider < 0: not taken from the server yet

    bool GodAllowed => cheats && (Application.isEditor || Debug.isDebugBuild);

    Rect GodRect
    {
        get
        {
            float k = Mathf.Max(1f, Screen.height / 720f);
            return new Rect(Screen.width - 320f * k, 150f * k, 305f * k, 500f * k);
        }
    }

    bool OverGodPanel(Vector2 screen) =>
        godOpen && !PadOpen && GodRect.Contains(new Vector2(screen.x, Screen.height - screen.y));

    void UpdateGodMode()
    {
        if (!GodAllowed) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) godOpen = !godOpen;
        if (!autoCue && !autoPlay && !autoLevel) return;
        if (Blocked || client.Waiting || Count <= 0 || Time.time < autoWait) return;

        if (autoLevel)
        {
            autoWait = Time.time + 0.5f;
            SkipLevel();
            return;
        }

        var r = Get(frontier);
        if (autoPlay)
        {
            if (view != frontier) { Move(frontier - view); autoWait = Time.time + 0.4f; return; }
            if (client.TokenBarFull && client.LastMiss == frontier) { UseTokens(); autoWait = Time.time + 0.6f; return; }
            if (r.mode == ReelState.Mode.Wrong && Time.time - r.resultAt > 0.9f && client.Hp > 0) { Activate(SignButton.Action.Reroll); return; }
        }

        if (r.mode != ReelState.Mode.Spin || view != frontier || client.Hp <= 0) return;
        // a bouncing box is a sure hit; auto play does not wait for one
        bool now = client.BounceReel == frontier || autoPlay;
        if (now && Time.time > autoWait) { autoWait = Time.time + 0.5f; Activate(SignButton.Action.Stop); }
    }

    // boxes of each kind in the level, one "name left/all" each. A rolled Special still counts as its kind;
    // an Imposter counts as Special, the server disguises it until it is rolled.
    public static string[] BoxCounts(long reelCount, JObject kinds, JObject done)
    {
        string[] names = { "NORMAL", "MINI BOSS", "BOSS", "SPECIAL", "SUPER" };
        var all = new long[5];
        var gone = new long[5];
        all[0] = reelCount;
        if (kinds != null)
            foreach (var p in kinds.Properties())
            {
                string kind = (string)p.Value;
                int i = kind == "debuff" ? 1 : kind == "boss" ? 2 : kind == "super" || kind == "used_super" ? 4 : 3;
                all[i]++;
                all[0]--;
                if (done?[p.Name] != null) gone[i]++;
            }
        if (done != null)
            foreach (var p in done.Properties())
                if (kinds?[p.Name] == null) gone[0]++;
        var parts = new string[5];
        for (int i = 0; i < 5; i++) parts[i] = $"{names[i]} {all[i] - gone[i]}/{all[i]}";
        return parts;
    }

    void Switch(string label, bool on, string field)
    {
        bool wanted = GUILayout.Toggle(on, label);
        if (wanted != on) client.SendDebug(new JObject { [field] = wanted });
    }

    void DrawGodMode()
    {
        if (!godOpen || !GodAllowed || PadOpen) return;
        float k = Mathf.Max(1f, Screen.height / 720f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
        var area = GodRect;
        area = new Rect(area.x / k, area.y / k, area.width / k, area.height / k);

        GUILayout.BeginArea(area, GUI.skin.box);
        godScroll = GUILayout.BeginScrollView(godScroll);
        GUILayout.Label("GOD MODE  (F1 để đóng)  -  " + (client.Offline ? "OFFLINE" : "SERVER THẬT"));
        string bounce = client.BounceReel < 0 ? "chưa có hộp nảy" : $"hộp {client.BounceReel + 1} đang nảy (chắc chắn trúng)";
        GUILayout.Label($"Level {levelNumber}  hộp {view + 1}/{Count}  HP {client.Hp}  token {client.Tokens}/{client.TokenCap}  vàng {client.Gold}\n{bounce}");

        GUILayout.Space(4);
        autoCue = GUILayout.Toggle(autoCue, " Tự bấm khi hộp nảy");
        autoPlay = GUILayout.Toggle(autoPlay, " Tự chơi (stop, reroll, skip)");
        autoLevel = GUILayout.Toggle(autoLevel, " Tự qua màn liên tục");
        if (GUILayout.Button("Qua màn ngay")) SkipLevel();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Level", GUILayout.Width(45));
        levelInput = Digits(GUILayout.TextField(levelInput, MaxLevelDigits), MaxLevelDigits);
        if (GUILayout.Button("Đặt", GUILayout.Width(50)) && long.TryParse(levelInput, out long lv) && lv >= 1 && lv <= MaxLevel
            && !client.Waiting && client.SetLevel(lv)) { levelInput = ""; GUI.FocusControl(null); BeginLoading(); }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Hộp", GUILayout.Width(45));
        reelInput = Digits(GUILayout.TextField(reelInput, MaxLevelDigits), MaxLevelDigits);
        if (GUILayout.Button("Tới", GUILayout.Width(50)) && long.TryParse(reelInput, out long box) && TryJump(box)) GUI.FocusControl(null);
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        bool allowed = client.DebugAllowed;
        GUILayout.Label(allowed ? "Máu, token, may mắn:" : "Server đã tắt debug (reel_config.debug = false)");
        GUI.enabled = allowed && !client.Waiting;
        Switch(" Luôn trúng", client.GodHit, "always_hit");
        Switch(" Lượt nào cũng nảy", client.GodBounce, "always_bounce");
        Switch(" Máu vô hạn", client.GodHealth, "endless_health");
        Switch(" Token vô hạn", client.GodTokens, "endless_tokens");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Đầy máu")) client.SendDebug(new JObject { ["hp"] = client.HpMax });
        if (GUILayout.Button("Còn 5 máu")) client.SendDebug(new JObject { ["hp"] = 5 });
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Đầy token")) client.SendDebug(new JObject { ["tokens"] = client.TokenCap });
        if (GUILayout.Button("Xoá token")) client.SendDebug(new JObject { ["tokens"] = 0 });
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+100 vàng")) client.SendDebug(new JObject { ["gold"] = client.Gold + 100 });
        if (GUILayout.Button("Vàng = -50")) client.SendDebug(new JObject { ["gold"] = -50 });
        GUILayout.EndHorizontal();
        if (rateSlider < 0f)
        {
            rateSlider = sentRate = Mathf.Round(client.GodSpecialRate * 100f) / 100f;
            superSlider = sentSuper = Mathf.Round(client.GodSuperChance * 100f) / 100f;
        }
        GUILayout.Label("Tỉ lệ Special rơi sau mỗi lượt: " + Mathf.RoundToInt(rateSlider * 100f) + "%");
        rateSlider = GUILayout.HorizontalSlider(rateSlider, 0f, 1f);
        GUILayout.Label("Trong số đó là Super: " + Mathf.RoundToInt(superSlider * 100f) + "%");
        superSlider = GUILayout.HorizontalSlider(superSlider, 0f, 1f);
        // a moved slider goes to the server once it is free; the override stays until the session ends
        float rate = Mathf.Round(rateSlider * 100f) / 100f, super = Mathf.Round(superSlider * 100f) / 100f;
        if ((rate != sentRate || super != sentSuper) && client.SendDebug(new JObject { ["special_rate"] = rate, ["super_chance"] = super }))
        {
            sentRate = rate;
            sentSuper = super;
        }

        GUILayout.Label("Gọi hộp ra ở hộp đang chơi:");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Special")) client.SendDebug(new JObject { ["spawn"] = "special" });
        if (GUILayout.Button("Super")) client.SendDebug(new JObject { ["spawn"] = "super" });
        if (GUILayout.Button("Imposter")) client.SendDebug(new JObject { ["spawn"] = "imposter" });
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Boss")) client.SendDebug(new JObject { ["spawn"] = "boss" });
        if (GUILayout.Button("Mini boss")) client.SendDebug(new JObject { ["spawn"] = "debuff" });
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.matrix = old;
    }
}
