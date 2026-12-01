using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class ReelCarousel : MonoBehaviour
{
    [Header("References")]
    [Tooltip("ReelServerClient component (usually on the same object)")]
    [SerializeField] ReelServerClient client;
    [Tooltip("Reel model: drag ToyReel.fbx here")]
    [SerializeField] GameObject reelPrefab;

    [Header("Layout")]
    [Tooltip("Distance between two boxes (meters)")]
    [SerializeField] float spacing = 2.6f;
    [Tooltip("Boxes further from the center are pushed further back")]
    [SerializeField] float sideDepth = 0.35f;
    [Tooltip("Inward tilt of the side boxes (degrees per slot)")]
    [SerializeField] float sideYaw = -12f;
    [Tooltip("Slide speed when snapping to a box: higher = faster")]
    [SerializeField] float slideSharpness = 10f;
    [Tooltip("Extra rotation if the box faces backwards or lies on its back")]
    [SerializeField] Vector3 rotationFix = Vector3.zero;

    [Header("Motion")]
    [Tooltip("Spin speed (symbols per second)")]
    [SerializeField] float spinSpeed = 10f;
    [Tooltip("Remaining speed while waiting for the server result")]
    [SerializeField] float slowSpeed = 3f;
    [Tooltip("Seconds to wait after the last reel lands before showing the Level Cleared panel")]
    [SerializeField] float levelDelay = 0.5f;
    [Tooltip("Shortest time (seconds) the Loading screen stays up, so it never just flickers")]
    [SerializeField] float minLoadingTime = 0.6f;

    [Header("Display")]
    [Tooltip("Boxes shown on each side of the center box (1 = center + one neighbour each side)")]
    [SerializeField, Range(0, 3)] int sideCount = 2;
    [Tooltip("Background color: side boxes fade toward this color")]
    [SerializeField] Color background = new Color(0.06f, 0.05f, 0.09f);
    [Tooltip("Brightness of the outermost visible box (0 = fully dark)")]
    [SerializeField, Range(0, 1)] float farBrightness = 0.45f;
    [Tooltip("Size of the outermost visible box compared to the center box")]
    [SerializeField, Range(0.5f, 1f)] float sideScale = 0.85f;

    [Header("Input")]
    [Tooltip("Pointer movement (pixels) before a press becomes a drag instead of a click")]
    [SerializeField] float dragThreshold = 12f;
    [Tooltip("Longest slide (in slots) when jumping far away")]
    [SerializeField] float maxJumpSlide = 3f;

    [Header("Test Panel")]
    [Tooltip("Show the Go to reel / Set level panel")]
    [SerializeField] bool showPanel = true;
    [SerializeField] Rect panelRect = new Rect(20, 80, 320, 120);

    int Half => sideCount + 1;
    float MaxDist => sideCount + 1f;
    static readonly string[] Names = { "Many Eyes", "Stitched Bear", "Fang Bunny", "Evil Sun", "Spider", "Crying Ghost", "Broken Heart", "Slashed Smile" };

    ReelView[] pool;
    readonly Dictionary<long, ReelState> reels = new();
    long view, pending = -1;
    float viewOffset, dragCells;
    bool pressing, dragging;
    Vector2 pressPos;
    double pressTime;
    Camera cam;
    Quaternion baseRot;
    InputAction press, key, left, right;
    string reelInput = "", levelInput = "";
    long clearedLevel;
    bool clearedShown;
    GUIStyle titleStyle, textStyle, buttonStyle;

    long levelNumber, levelCount;
    int levelTarget;
    bool waitingStart = true;
    float loadingUntil;

    bool Loading => waitingStart || Time.unscaledTime < loadingUntil;
    bool Blocked => clearedLevel > 0 || Loading;

    long Count => levelCount;
    static bool Typing => GUIUtility.keyboardControl != 0;

    void Awake()
    {
        cam = Camera.main;
        cam.backgroundColor = background;
        baseRot = Quaternion.Euler(rotationFix);
        pool = new ReelView[Half * 2 + 1];
        for (int k = 0; k < pool.Length; k++) pool[k] = new ReelView(reelPrefab, transform, cam, baseRot);

        press = new InputAction(type: InputActionType.Button, binding: "<Pointer>/press");
        press.performed += OnPointerDown;
        press.canceled += OnPointerUp;
        key = new InputAction(binding: "<Keyboard>/space");
        key.AddBinding("<Keyboard>/enter");
        key.performed += c =>
        {
            if (Typing) return;
            if (clearedShown) NextLevel();
            else if (!Blocked) Tap(ReelServerClient.FromInputTime(c.time));
        };
        left = new InputAction(binding: "<Keyboard>/leftArrow");
        right = new InputAction(binding: "<Keyboard>/rightArrow");
        left.performed += _ => { if (!Typing && !Blocked) Move(-1); };
        right.performed += _ => { if (!Typing && !Blocked) Move(1); };
        press.Enable(); key.Enable(); left.Enable(); right.Enable();

        client.OnStarted += BuildLevel;
        client.OnStopResult += OnResult;
    }

    void OnDestroy() { press?.Dispose(); key?.Dispose(); left?.Dispose(); right?.Dispose(); }

    void BuildLevel()
    {
        levelNumber = client.Level;
        levelCount = client.ReelCount;
        levelTarget = client.Target;
        reels.Clear();
        view = 0;
        pending = -1;
        viewOffset = 0;
        dragCells = 0;
        clearedLevel = 0;
        clearedShown = false;
        CancelInvoke(nameof(ShowCleared));
        waitingStart = false;
        loadingUntil = Mathf.Max(loadingUntil, Time.unscaledTime);
    }

    void ShowCleared() => clearedShown = clearedLevel > 0;

    void NextLevel()
    {
        if (!clearedShown) return;
        if (!client.ContinueToNextLevel()) return;
        BeginLoading();
    }

    void BeginLoading()
    {
        clearedShown = false;
        waitingStart = true;
        loadingUntil = Time.unscaledTime + minLoadingTime;
        pressing = dragging = false;
        dragCells = 0;
    }

    ReelState Get(long i)
    {
        if (!reels.TryGetValue(i, out var r))
        {
            r = new ReelState { phase = Phase(i), offset = UnityEngine.Random.value * 8 };
            if (client.Done?[i.ToString()] != null) r.SetDone(levelTarget);
            reels[i] = r;
        }
        return r;
    }

    static int Phase(long i) => (int)(((ulong)i * 11400714819323198485UL) >> 61);

    void Move(long d)
    {
        if (Count <= 0) return;
        long old = view;
        long target = d > 0 && view > long.MaxValue - d ? long.MaxValue : view + d;
        view = Math.Clamp(target, 0, Count - 1);
        viewOffset = Mathf.Clamp(viewOffset - (view - old), -maxJumpSlide, maxJumpSlide);
    }

    void JumpTo(long reelNumber) => Move(reelNumber - 1 - view);

    bool OverPanel(Vector2 screen) =>
        showPanel && panelRect.Contains(new Vector2(screen.x, Screen.height - screen.y));

    void OnPointerDown(InputAction.CallbackContext c)
    {
        if (Pointer.current == null) return;
        var p = Pointer.current.position.ReadValue();
        if (Blocked || OverPanel(p)) return;
        pressing = true;
        dragging = false;
        pressPos = p;
        pressTime = ReelServerClient.FromInputTime(c.time);
        dragCells = 0;
    }

    void OnPointerUp(InputAction.CallbackContext c)
    {
        if (!pressing) return;
        pressing = false;
        if (!dragging) { Tap(pressTime); return; }
        float d = dragCells;
        viewOffset -= d;
        dragCells = 0;
        dragging = false;
        Move(-(long)Mathf.Round(d));
    }

    float PixelsPerCell()
    {
        float a = cam.WorldToScreenPoint(transform.position).x;
        float b = cam.WorldToScreenPoint(transform.position + Vector3.right * spacing).x;
        return Mathf.Max(1f, Mathf.Abs(b - a));
    }

    void UpdateDrag()
    {
        if (!pressing || Pointer.current == null) return;
        float dx = Pointer.current.position.ReadValue().x - pressPos.x;
        if (!dragging && Mathf.Abs(dx) > dragThreshold) dragging = true;
        if (!dragging) return;
        float raw = dx / PixelsPerCell();
        float minDrag = (float)(view - (Count - 1)) + viewOffset - 0.4f;
        float maxDrag = view + viewOffset + 0.4f;
        dragCells = Mathf.Clamp(raw, minDrag, maxDrag);
    }

    void Tap(double t)
    {
        if (Count <= 0) return;
        var r = Get(view);
        if (r.mode == ReelState.Mode.Wrong) { r.Respin(); return; }
        if (r.mode != ReelState.Mode.Spin) return;
        if (!client.StopReel(view, t)) return;
        r.BeginStop();
        pending = view;
    }

    void OnResult(JObject o)
    {
        long landed = pending;
        if (pending >= 0) Get(pending).Land((int)o["symbol"], (bool)o["correct"]);
        pending = -1;
        if ((bool)o["level_clear"])
        {
            clearedLevel = levelNumber;
            lastReel = landed;
            clearScheduled = false;
        }
    }

    long lastReel = -1;
    bool clearScheduled;

    void WatchLevelClear()
    {
        if (clearedLevel <= 0 || clearScheduled || clearedShown) return;
        bool landed = lastReel < 0 || !reels.TryGetValue(lastReel, out var r) || r.mode == ReelState.Mode.Correct;
        if (!landed) return;
        clearScheduled = true;
        Invoke(nameof(ShowCleared), levelDelay);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var r in reels.Values) r.Tick(dt, spinSpeed, slowSpeed);
        WatchLevelClear();

        if (Loading)
        {
            foreach (var p in pool) p.Hide();
            return;
        }
        viewOffset = Mathf.Lerp(viewOffset, 0, 1 - Mathf.Exp(-slideSharpness * dt));
        UpdateDrag();

        float rel = viewOffset - dragCells;
        float fl = Mathf.Floor(rel);
        long baseIdx = view + (long)fl;
        float frac = rel - fl;

        int h = (pool.Length - 1) / 2;
        for (int k = -h; k <= h; k++)
        {
            var v = pool[k + h];
            long i = baseIdx + k;
            float x = k - frac, d = Mathf.Abs(x);
            if (i < 0 || i >= Count || d >= MaxDist) { v.Hide(); continue; }
            var r = Get(i);
            float near = sideCount > 0 ? Mathf.Clamp01(d / sideCount) : 1f;
            float bright = Mathf.Lerp(1f, farBrightness, Mathf.SmoothStep(0, 1, near));
            float alpha = 1f - Mathf.SmoothStep(0, 1, d - sideCount);
            var pos = new Vector3(x * spacing, 0, d * d * sideDepth);
            float scale = Mathf.Lerp(1f, sideScale, near);
            v.Show(r.offset, r.phase, pos, x * sideYaw, scale, bright, alpha, baseRot, background);
        }
    }

    void OnGUI()
    {
        if (Loading) { DrawLoading(); return; }
        var s = Count > 0 ? Get(view) : null;
        GUI.Label(new Rect(20, 20, 900, 30), $"Level {levelNumber:N0}   Target: {Names[levelTarget]}   Reel {view + 1:N0}/{Count:N0}");
        GUI.Label(new Rect(20, 45, 900, 30), $"Timer: {client.Elapsed:0.00}s   {(client.Waiting ? "(waiting for server)" : "")}   {s?.mode}");

        if (clearedShown) { DrawClearedPanel(); return; }

        if (!showPanel) return;
        GUILayout.BeginArea(panelRect, GUI.skin.box);

        int reelDigits = Count.ToString().Length;
        GUILayout.BeginHorizontal();
        GUILayout.Label("Go to reel", GUILayout.Width(80));
        reelInput = Digits(GUILayout.TextField(reelInput, reelDigits), reelDigits);
        bool reelOk = long.TryParse(reelInput, out long n) && n >= 1 && n <= Count;
        GUI.enabled = reelOk;
        if (GUILayout.Button("Go", GUILayout.Width(50))) { JumpTo(n); GUI.FocusControl(null); }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Set level", GUILayout.Width(80));
        levelInput = Digits(GUILayout.TextField(levelInput, MaxLevelDigits), MaxLevelDigits);
        bool levelOk = long.TryParse(levelInput, out long lv) && lv >= 1 && lv <= MaxLevel;
        GUI.enabled = levelOk && !client.Waiting;
        if (GUILayout.Button("Set", GUILayout.Width(50)) && client.SetLevel(lv)) { levelInput = ""; GUI.FocusControl(null); BeginLoading(); }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        string problem =
            reelInput.Length > 0 && !reelOk ? $"Reel must be 1 – {Count:N0}" :
            levelInput.Length > 0 && !levelOk ? $"Level must be 1 – {MaxLevel:N0}" : null;
        if (problem != null)
        {
            var oldColor = GUI.contentColor;
            GUI.contentColor = new Color(1f, 0.45f, 0.4f);
            GUILayout.Label(problem);
            GUI.contentColor = oldColor;
        }
        else
        {
            GUILayout.Label($"Reel 1 – {Count:N0}   ·   Level 1 – {MaxLevel:N0}");
        }
        GUILayout.Label("Click: stop   Hold + drag: slide   ← →: move");
        GUILayout.EndArea();
    }

    const long MaxLevel = 4503599627370495;
    const int MaxLevelDigits = 16;

    static string Digits(string s, int maxLen)
    {
        var sb = new System.Text.StringBuilder(maxLen);
        foreach (char ch in s)
        {
            if (sb.Length >= maxLen) break;
            if (ch < '0' || ch > '9') continue;
            if (ch == '0' && sb.Length == 0) continue;
            sb.Append(ch);
        }
        return sb.ToString();
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        textStyle.normal.textColor = Color.white;
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold };
    }

    void DrawLoading()
    {
        EnsureStyles();
        var old = GUI.color;
        GUI.color = background;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        float cy = Screen.height / 2f;
        string dots = new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
        string title = client.Ready && client.Level > 0 ? $"LOADING LEVEL {client.Level:N0}" : "LOADING";
        GUI.Label(new Rect(0, cy - 60, Screen.width, 50), title, titleStyle);

        bool failed = waitingStart && !client.Waiting;
        if (!failed)
        {
            GUI.Label(new Rect(0, cy, Screen.width, 30), "Building reels" + dots, textStyle);
            float w = 300, t = Mathf.Repeat(Time.unscaledTime * 0.8f, 1f);
            var bar = new Rect((Screen.width - w) / 2, cy + 45, w, 8);
            GUI.color = new Color(1, 1, 1, 0.15f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(bar.x + (w - 80) * t, bar.y, 80, bar.height), Texture2D.whiteTexture);
            GUI.color = old;
            return;
        }

        string msg = client.Ready ? "Could not reach the server." : "Not logged in: start the game from the Login scene.";
        GUI.Label(new Rect(0, cy, Screen.width, 30), msg, textStyle);
        if (client.Ready && GUI.Button(new Rect((Screen.width - 200) / 2, cy + 45, 200, 50), "Retry", buttonStyle))
            client.ContinueToNextLevel();
    }

    void DrawClearedPanel()
    {
        EnsureStyles();

        var screen = new Rect(0, 0, Screen.width, Screen.height);
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.6f);
        GUI.DrawTexture(screen, Texture2D.whiteTexture);
        GUI.color = old;

        float w = 460, hgt = 260;
        var box = new Rect((Screen.width - w) / 2, (Screen.height - hgt) / 2, w, hgt);
        GUI.Box(box, GUIContent.none);
        GUI.Label(new Rect(box.x, box.y + 25, w, 50), $"LEVEL {clearedLevel:N0} CLEARED", titleStyle);
        GUI.Label(new Rect(box.x, box.y + 85, w, 30), $"Next: level {client.Level:N0}  ·  {client.ReelCount:N0} reels", textStyle);
        GUI.Label(new Rect(box.x, box.y + 115, w, 30), $"New target: {Names[client.Target]}", textStyle);

        GUI.enabled = !client.Waiting;
        if (GUI.Button(new Rect(box.x + (w - 260) / 2, box.y + 170, 260, 60), client.Waiting ? "Loading..." : "Next Level  ▶", buttonStyle))
            NextLevel();
        GUI.enabled = true;
    }
}