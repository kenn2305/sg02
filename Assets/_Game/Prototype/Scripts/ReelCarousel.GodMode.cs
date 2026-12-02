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
            if (r.mode == ReelState.Mode.Wrong && Time.time - r.resultAt > 0.9f && client.Hp > 0) { Activate(SignButton.Action.Reroll, 0); return; }
        }

        if (r.mode != ReelState.Mode.Spin || view != frontier || client.Hp <= 0) return;
        bool now = CueShowing(r) && client.Elapsed - client.CueAt > 0.05;
        // auto play does not wait for a shake that is not coming
        if (!now && autoPlay) now = client.CueAt < 0 ? client.Elapsed > 0.8 : client.Elapsed > client.CueAt + client.CueWindow + 0.3;
        if (now) Activate(SignButton.Action.Stop, Time.realtimeSinceStartupAsDouble);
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
        string cue = client.CueAt < 0 ? "lượt này không nảy"
                   : client.Elapsed < client.CueAt ? $"nảy sau {client.CueAt - client.Elapsed:0.0}s" : "đã qua nhịp nảy";
        GUILayout.Label($"Level {levelNumber}  hộp {view + 1}/{Count}  HP {client.Hp}  token {client.Tokens}/{client.TokenCap}\n{cue}");

        GUILayout.Space(4);
        autoCue = GUILayout.Toggle(autoCue, " Tự bấm đúng lúc hộp nảy");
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
        Switch(" Lượt nào cũng nảy", client.GodCue, "always_cue");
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
        GUI.enabled = true;
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.matrix = old;
    }
}
