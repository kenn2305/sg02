using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class GodModePanel
{
    private const int MaxDigits = 16;

    private readonly IReelDebug client;
    private readonly LevelBoxes boxes;
    private readonly CarouselCursor cursor;
    private readonly PlayerActions actions;
    private readonly PlayGate gate;
    private readonly SkipControl skip;
    private readonly Action skipLevel, beginLoading;
    private bool open, autoCue, autoPlay, autoLevel;
    private string levelInput = "", boxInput = "";
    private float autoWait;
    private Vector2 scroll;
    private float rateSlider = -1f, superSlider, sentRate, sentSuper;

    public GodModePanel(IReelDebug client, LevelBoxes boxes, CarouselCursor cursor, PlayerActions actions, PlayGate gate, SkipControl skip,
                        Action skipLevel, Action beginLoading)
    {
        this.client = client;
        this.boxes = boxes;
        this.cursor = cursor;
        this.actions = actions;
        this.gate = gate;
        this.skip = skip;
        this.skipLevel = skipLevel;
        this.beginLoading = beginLoading;
    }

    private static float Scale => Mathf.Max(1f, ScreenUnit.Value);

    private static Rect Area => new Rect(Screen.width - 320f * Scale, 150f * Scale, 305f * Scale, 500f * Scale);

    public bool Covers(Vector2 screen) => open && Area.Contains(new Vector2(screen.x, Screen.height - screen.y));

    public void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) open = !open;
        if (autoCue || autoPlay || autoLevel) Automate();
    }

    private void Automate()
    {
        if (!gate.Idle || boxes.Count <= 0 || Time.time < autoWait) return;
        if (autoLevel)
        {
            autoWait = Time.time + 0.5f;
            skipLevel();
            return;
        }

        long frontier = boxes.Frontier;
        var reel = boxes.Get(frontier);
        var state = client.State;
        if (autoPlay)
        {
            if (cursor.View != frontier)
            {
                cursor.MoveTo(frontier);
                autoWait = Time.time + 0.4f;
                return;
            }
            if (state.TokenBarFull && state.LastMiss == frontier)
            {
                skip.UseTokens();
                autoWait = Time.time + 0.6f;
                return;
            }
            if (reel.Mode == ReelMode.Wrong && state.Hp > 0)
            {
                actions.Activate(SignButton.Action.Reroll);
                return;
            }
        }

        if (reel.Mode != ReelMode.Spin || cursor.View != frontier || state.Hp <= 0) return;
        if (state.BounceReel != frontier && !autoPlay) return;
        autoWait = Time.time + 0.5f;
        actions.Activate(SignButton.Action.Stop);
    }

    public void Draw()
    {
        if (!open) return;
        float k = Scale;
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
        var area = Area;
        GUILayout.BeginArea(new Rect(area.x / k, area.y / k, area.width / k, area.height / k), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        DrawStatus();
        DrawAutomation();
        DrawCheats();
        GUI.enabled = true;
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.matrix = old;
    }

    private void DrawStatus()
    {
        var state = client.State;
        GUILayout.Label("GOD MODE  (F1 để đóng)  -  " + (client.Offline ? "OFFLINE" : "SERVER THẬT"));
        string bounce = state.BounceReel < 0 ? "chưa có hộp nảy" : $"hộp {state.BounceReel + 1} đang nảy (chắc chắn trúng)";
        GUILayout.Label($"Level {boxes.Level}  hộp {cursor.View + 1}/{boxes.Count}  HP {state.Hp}  token {state.Tokens}/{state.TokenCap}  vàng {state.Gold}\n{bounce}");
    }

    private void DrawAutomation()
    {
        GUILayout.Space(4);
        autoCue = GUILayout.Toggle(autoCue, " Tự bấm khi hộp nảy");
        autoPlay = GUILayout.Toggle(autoPlay, " Tự chơi (stop, reroll, skip)");
        autoLevel = GUILayout.Toggle(autoLevel, " Tự qua màn liên tục");
        if (GUILayout.Button("Qua màn ngay")) skipLevel();

        if (NumberRow("Level", ref levelInput, "Đặt", out long level) && level <= ReelRules.MaxLevel && !client.Waiting && client.SetLevel(level))
        {
            levelInput = "";
            GUI.FocusControl(null);
            beginLoading();
        }
        if (NumberRow("Hộp", ref boxInput, "Tới", out long box) && cursor.TryJump(box)) GUI.FocusControl(null);
    }

    private static bool NumberRow(string label, ref string input, string button, out long value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(45));
        input = Digits(GUILayout.TextField(input, MaxDigits), MaxDigits);
        bool pressed = GUILayout.Button(button, GUILayout.Width(50));
        GUILayout.EndHorizontal();
        return long.TryParse(input, out value) && pressed && value >= 1;
    }

    private static string Digits(string s, int maxLength)
    {
        var digits = new System.Text.StringBuilder(maxLength);
        foreach (char c in s)
        {
            if (digits.Length >= maxLength) break;
            if (c < '0' || c > '9' || (c == '0' && digits.Length == 0)) continue;
            digits.Append(c);
        }
        return digits.ToString();
    }

    private void DrawCheats()
    {
        var state = client.State;
        GUILayout.Space(8);
        GUILayout.Label(state.DebugAllowed ? "Máu, token, may mắn:" : "Server đã tắt debug (reel_config.debug = false)");
        GUI.enabled = state.DebugAllowed && gate.Idle;
        Switch(" Luôn trúng", state.God.Hit, "always_hit");
        Switch(" Lượt nào cũng nảy", state.God.Bounce, "always_bounce");
        Switch(" Máu vô hạn", state.God.Health, "endless_health");
        Switch(" Token vô hạn", state.God.Tokens, "endless_tokens");
        Row(("Đầy máu", "hp", state.HpMax), ("Còn 5 máu", "hp", 5));
        Row(("Đầy token", "tokens", state.TokenCap), ("Xoá token", "tokens", 0));
        Row(("+100 vàng", "gold", state.Gold + 100), ("Vàng = -50", "gold", -50));
        DrawSliders();
        GUILayout.Label("Gọi hộp ra ở hộp đang chơi:");
        Row(("Gift", "spawn", "special"), ("Super Gift", "spawn", "super"), ("Imposter", "spawn", "imposter"));
        Row(("Boss", "spawn", "boss"), ("Mini boss", "spawn", "debuff"));
    }

    private void Switch(string label, bool on, string field)
    {
        bool wanted = GUILayout.Toggle(on, label);
        if (wanted != on) client.SendDebug(new JObject { [field] = wanted });
    }

    private void Row(params (string label, string field, JToken value)[] buttons)
    {
        GUILayout.BeginHorizontal();
        foreach (var button in buttons)
            if (GUILayout.Button(button.label)) client.SendDebug(new JObject { [button.field] = button.value });
        GUILayout.EndHorizontal();
    }

    private void DrawSliders()
    {
        var god = client.State.God;
        if (rateSlider < 0f)
        {
            rateSlider = sentRate = Round(god.SpecialRate);
            superSlider = sentSuper = Round(god.SuperChance);
        }
        GUILayout.Label("Tỉ lệ Special rơi sau mỗi lượt: " + Mathf.RoundToInt(rateSlider * 100f) + "%");
        rateSlider = GUILayout.HorizontalSlider(rateSlider, 0f, 1f);
        GUILayout.Label("Trong số đó là Super: " + Mathf.RoundToInt(superSlider * 100f) + "%");
        superSlider = GUILayout.HorizontalSlider(superSlider, 0f, 1f);
        float rate = Round(rateSlider), super = Round(superSlider);
        if (rate == sentRate && super == sentSuper) return;
        if (!client.SendDebug(new JObject { ["special_rate"] = rate, ["super_chance"] = super })) return;
        sentRate = rate;
        sentSuper = super;
    }

    private static float Round(float value) => Mathf.Round(value * 100f) / 100f;
}
