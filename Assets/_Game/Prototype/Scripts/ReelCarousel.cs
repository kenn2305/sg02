using System;
using System.Collections;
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
    [Tooltip("Seconds to wait after the last reel lands before zooming into the target board")]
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
    [Tooltip("Longest slide (in slots) when jumping far away")]
    [SerializeField] float maxJumpSlide = 3f;

    [Header("Sign Buttons")]
    [Tooltip("PREV, STOP, REROLL and NEXT signs in the scene")]
    [SerializeField] SignButton[] signs;

    [Header("Target Board")]
    [Tooltip("Board that shows the target, level and box number")]
    [SerializeField] TargetBoard board;

    [Header("Jump Pad")]
    [Tooltip("Keypad opened by the JUMP sign")]
    [SerializeField] JumpPad pad;

    [Header("Box Numbers")]
    [Tooltip("Height of the number under each box")]
    [SerializeField] float numberSize = 0.4f;
    [Tooltip("How far below the middle of a box the number sits")]
    [SerializeField] float numberDrop = 1.55f;

    [Header("Cheat")]
    [Tooltip("Editor and development builds only: type SAIGAME to clear the level")]
    [SerializeField] bool cheats = true;

    [Header("Test Panel")]
    [Tooltip("Show the Go to reel / Set level panel")]
    [SerializeField] bool showPanel = true;
    [SerializeField] Rect panelRect = new Rect(20, 80, 320, 120);

    int Half => sideCount + 1;
    float MaxDist => sideCount + 1f;
    static readonly string[] Names = { "Many Eyes", "Stitched Bear", "Fang Bunny", "Evil Sun", "Spider", "Crying Ghost", "Broken Heart", "Slashed Smile" };

    ReelView[] pool;
    ToyBurst burst;
    ToyNumber[] numbers;
    // boxes are solved in order: only the first unsolved one can be stopped
    readonly HashSet<long> solved = new();
    long frontier, lastSolved = -1;
    int cheatIndex;
    static readonly Key[] CheatWord = { Key.S, Key.A, Key.I, Key.G, Key.A, Key.M, Key.E };
    float movedAt = -100f;
    int moveDir;
    readonly Dictionary<long, ReelState> reels = new();
    long view, pending = -1;
    float viewOffset;
    Camera cam;
    Quaternion baseRot;
    InputAction click, key, left, right;
    string reelInput = "", levelInput = "";
    long clearedLevel;
    bool changingLevel, levelReady;
    GUIStyle titleStyle, textStyle, buttonStyle;

    long levelNumber, levelCount;
    int levelTarget;
    bool waitingStart = true;
    float loadingUntil;

    bool Loading => waitingStart || Time.unscaledTime < loadingUntil;
    bool PadOpen => pad != null && pad.IsOpen;
    bool Blocked => clearedLevel > 0 || changingLevel || Loading || PadOpen;

    long Count => levelCount;
    static bool Typing => GUIUtility.keyboardControl != 0;

    void Awake()
    {
        cam = Camera.main;
        cam.backgroundColor = background;
        baseRot = Quaternion.Euler(rotationFix);
        pool = new ReelView[Half * 2 + 1];
        for (int k = 0; k < pool.Length; k++) pool[k] = new ReelView(reelPrefab, transform, cam, baseRot);
        burst = new GameObject("ToyBurst").AddComponent<ToyBurst>();
        burst.Init(reelPrefab.GetComponentInChildren<Renderer>().sharedMaterial);
        board.Init(reelPrefab, cam, baseRot, background);
        numbers = new ToyNumber[pool.Length];
        for (int k = 0; k < numbers.Length; k++) numbers[k] = new ToyNumber("BoxLabel", board.DigitSheet, transform, numberSize, 2.2f);
        if (pad != null) pad.Init(cam, board.DigitSheet, TryJump);

        click = new InputAction(type: InputActionType.Button, binding: "<Pointer>/press");
        click.performed += OnClick;
        key = new InputAction(binding: "<Keyboard>/space");
        key.AddBinding("<Keyboard>/enter");
        key.performed += c =>
        {
            if (!Typing && !Blocked) Tap(ReelServerClient.FromInputTime(c.time));
        };
        left = new InputAction(binding: "<Keyboard>/leftArrow");
        right = new InputAction(binding: "<Keyboard>/rightArrow");
        left.performed += c => { if (!Typing) Activate(SignButton.Action.Prev, 0); };
        right.performed += c => { if (!Typing) Activate(SignButton.Action.Next, 0); };
        click.Enable(); key.Enable(); left.Enable(); right.Enable();

        client.OnStarted += BuildLevel;
        client.OnStopResult += OnResult;
    }

    void OnDestroy() { click?.Dispose(); key?.Dispose(); left?.Dispose(); right?.Dispose(); }

    void BuildLevel()
    {
        levelNumber = client.Level;
        levelCount = client.ReelCount;
        levelTarget = client.Target;
        reels.Clear();
        burst.Clear();
        movedAt = -100f;
        ReadSolved();
        view = Math.Clamp(frontier, 0, Math.Max(0, Count - 1));
        if (pad != null) pad.Close();
        pending = -1;
        viewOffset = 0;
        clearedLevel = 0;
        clearScheduled = false;
        levelReady = true;
        waitingStart = false;
        loadingUntil = Mathf.Max(loadingUntil, Time.unscaledTime);
    }

    // the boxes the server already counts as solved
    void ReadSolved()
    {
        solved.Clear();
        frontier = 0;
        lastSolved = -1;
        if (client.Done == null) return;
        foreach (var entry in client.Done.Properties())
            if (long.TryParse(entry.Name, out long i)) MarkSolved(i);
    }

    void MarkSolved(long i)
    {
        solved.Add(i);
        lastSolved = Math.Max(lastSolved, i);
        while (solved.Contains(frontier)) frontier++;
    }

    // zoom into the board, fetch the next level while the drum spins, reveal the new target
    IEnumerator ChangeLevel(Func<bool> request, float delay)
    {
        changingLevel = true;
        if (pad != null) pad.Close();
        yield return new WaitForSeconds(delay);
        yield return board.ZoomIn();

        board.StartSpin();
        levelReady = false;
        float since = Time.time;
        bool asked = request();
        while (asked && !levelReady && client.Waiting) yield return null;

        if (!levelReady)
        {
            // server unreachable: fall back to the loading screen with its Retry button
            board.CancelSpin();
            yield return board.ZoomOut();
            clearedLevel = 0;
            changingLevel = false;
            BeginLoading();
            yield break;
        }

        while (Time.time - since < 1f) yield return null;
        yield return board.SpinTo(levelTarget);
        burst.Play(board.WindowPosition);
        yield return new WaitForSeconds(1.2f);
        yield return board.ZoomOut();
        changingLevel = false;
    }

    void BeginLoading()
    {
        waitingStart = true;
        loadingUntil = Time.unscaledTime + minLoadingTime;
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
        if (view != old)
        {
            movedAt = Time.time;
            moveDir = view > old ? 1 : -1;
        }
    }

    void JumpTo(long reelNumber) => Move(reelNumber - 1 - view);

    bool TryJump(long boxNumber)
    {
        if (boxNumber < 1 || boxNumber > Count) return false;
        JumpTo(boxNumber);
        return true;
    }

    bool OverPanel(Vector2 screen) =>
        showPanel && !PadOpen && panelRect.Contains(new Vector2(screen.x, Screen.height - screen.y));

    SignButton SignAt(Vector2 screen)
    {
        if (OverPanel(screen) || !Physics.Raycast(cam.ScreenPointToRay(screen), out var hit)) return null;
        return hit.collider.GetComponentInParent<SignButton>();
    }

    void OnClick(InputAction.CallbackContext c)
    {
        if (Pointer.current == null) return;
        if (PadOpen) { pad.Click(Pointer.current.position.ReadValue()); return; }
        if (Blocked) return;
        var sign = SignAt(Pointer.current.position.ReadValue());
        if (sign != null) Activate(sign.Kind, ReelServerClient.FromInputTime(c.time));
    }

    // Space / Enter: reroll a wrong box, otherwise stop it
    void Tap(double t)
    {
        if (Count <= 0) return;
        bool wrong = Get(view).mode == ReelState.Mode.Wrong;
        Activate(wrong ? SignButton.Action.Reroll : SignButton.Action.Stop, t);
    }

    bool CanUse(SignButton.Action action)
    {
        if (Blocked || Count <= 0) return false;
        switch (action)
        {
            case SignButton.Action.Prev: return view > 0;
            case SignButton.Action.Next: return view < Count - 1;
            case SignButton.Action.Stop: return !client.Waiting && view == frontier && Get(view).mode == ReelState.Mode.Spin;
            case SignButton.Action.Jump: return pad != null;
            default: return Get(view).mode == ReelState.Mode.Wrong;
        }
    }

    // pressTime is only used by Stop
    void Activate(SignButton.Action action, double pressTime)
    {
        bool ok = CanUse(action);
        if (signs != null)
            foreach (var s in signs)
                if (s != null && s.Kind == action) { if (ok) s.Press(); else s.Deny(); }
        if (!ok)
        {
            // a later box can only be looked at: point at the one to solve first
            if (action == SignButton.Action.Stop && !Blocked && view > frontier) board.ShowHint(frontier + 1);
            return;
        }

        switch (action)
        {
            case SignButton.Action.Prev: Move(-1); break;
            case SignButton.Action.Next: Move(1); break;
            case SignButton.Action.Stop: TryStop(pressTime); break;
            case SignButton.Action.Jump: pad.Open(Count, lastSolved); break;
            default: Get(view).Respin(); break;
        }
    }

    void TryStop(double t)
    {
        if (!client.StopReel(view, t)) return;
        Get(view).BeginStop();
        pending = view;
    }

    void UpdateSigns()
    {
        if (signs == null) return;
        SignButton under = null;
        var pointer = Pointer.current;
        // a touch screen has no hover: only react while a finger is down
        if (pointer != null && !Blocked && (!(pointer is Touchscreen) || pointer.press.isPressed))
            under = SignAt(pointer.position.ReadValue());
        foreach (var s in signs)
        {
            if (s == null) continue;
            s.SetUsable(CanUse(s.Kind));
            s.SetHovered(s == under);
        }
    }

    void CheckLandings()
    {
        foreach (var pair in reels)
        {
            var r = pair.Value;
            if (!r.justLanded) continue;
            r.justLanded = false;
            if (r.mode == ReelState.Mode.Correct && pair.Key == view && !Loading)
                burst.Play(transform.TransformPoint(new Vector3(0f, 0.2f, -1.7f)));
        }
    }

    void OnResult(JObject o)
    {
        long landed = pending;
        if (pending >= 0)
        {
            Get(pending).Land((int)o["symbol"], (bool)o["correct"]);
            if ((bool)o["correct"]) MarkSolved(pending);
        }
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
        if (clearedLevel <= 0 || clearScheduled || changingLevel) return;
        bool landed = lastReel < 0 || !reels.TryGetValue(lastReel, out var r) || r.mode == ReelState.Mode.Correct;
        if (!landed) return;
        clearScheduled = true;
        StartCoroutine(ChangeLevel(client.ContinueToNextLevel, levelDelay));
    }

    // reads physical keys, so an input method editor cannot swallow the word
    void ReadCheat()
    {
        if (!cheats || Typing || !(Application.isEditor || Debug.isDebugBuild)) return;
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame) return;
        for (Key k = Key.A; k <= Key.Z; k++)
        {
            if (!keyboard[k].wasPressedThisFrame) continue;
            if (k == CheatWord[cheatIndex]) cheatIndex++;
            else cheatIndex = k == CheatWord[0] ? 1 : 0;
            if (cheatIndex < CheatWord.Length) continue;
            cheatIndex = 0;
            SkipLevel();
        }
    }

    // goes through the set-level script, then plays the normal level change
    void SkipLevel()
    {
        if (Blocked || client.Waiting || levelNumber >= MaxLevel) return;
        long next = levelNumber + 1;
        StartCoroutine(ChangeLevel(() => client.SetLevel(next), 0f));
    }

    void Update()
    {
        ReadCheat();
        float dt = Time.deltaTime;
        foreach (var r in reels.Values) r.Tick(dt, spinSpeed, slowSpeed);
        CheckLandings();
        WatchLevelClear();
        UpdateSigns();
        if (Count > 0)
        {
            board.SetInfo(levelNumber, view + 1);
            board.SetTarget(levelTarget);
        }

        if (Loading)
        {
            foreach (var p in pool) p.Hide();
            foreach (var n in numbers) n.root.gameObject.SetActive(false);
            return;
        }
        viewOffset = Mathf.Lerp(viewOffset, 0, 1 - Mathf.Exp(-slideSharpness * dt));

        float fl = Mathf.Floor(viewOffset);
        long baseIdx = view + (long)fl;
        float frac = viewOffset - fl;

        int h = (pool.Length - 1) / 2;
        for (int k = -h; k <= h; k++)
        {
            var v = pool[k + h];
            long i = baseIdx + k;
            float x = k - frac, d = Mathf.Abs(x);
            var number = numbers[k + h];
            if (i < 0 || i >= Count || d >= MaxDist) { v.Hide(); number.root.gameObject.SetActive(false); continue; }
            var r = Get(i);
            float near = sideCount > 0 ? Mathf.Clamp01(d / sideCount) : 1f;
            float bright = Mathf.Lerp(1f, farBrightness, Mathf.SmoothStep(0, 1, near));
            float alpha = 1f - Mathf.SmoothStep(0, 1, d - sideCount);
            var pos = new Vector3(x * spacing, 0, d * d * sideDepth);
            float scale = Mathf.Lerp(1f, sideScale, near);
            if (i > frontier) bright *= 0.7f;
            var pose = ReelAnim.Evaluate(r, Time.time);
            ReelAnim.Slide(ref pose, Time.time - movedAt, moveDir, 1f - Mathf.Clamp01(d));
            v.Show(r.offset, r.phase, pos, x * sideYaw, scale, bright, alpha, baseRot, background, pose);
            ShowNumber(number, i + 1, r.mode, i > frontier, pos, x * sideYaw, scale, bright, alpha, 1f - Mathf.Clamp01(d));
        }
    }

    // the box number under the front face: green when solved, red when wrong, grey while locked
    void ShowNumber(ToyNumber number, long value, ReelState.Mode mode, bool locked, Vector3 pos, float yaw, float scale,
                    float bright, float alpha, float center)
    {
        number.root.gameObject.SetActive(true);
        number.root.localPosition = pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0f, -numberDrop, -1.45f) * scale;
        number.root.localScale = Vector3.one * (scale * Mathf.Lerp(1f, 1.2f, center));
        Color c = mode == ReelState.Mode.Correct ? new Color(0.45f, 1f, 0.45f)
                : mode == ReelState.Mode.Wrong ? new Color(1f, 0.4f, 0.35f)
                : locked ? new Color(0.5f, 0.5f, 0.55f)
                : Color.Lerp(Color.white, new Color(1f, 0.82f, 0.28f), center);
        c = Color.Lerp(background, c, bright);
        c.a = alpha;
        number.Set(value.ToString(), c);
    }

    void OnGUI()
    {
        if (Loading) { DrawLoading(); return; }
        if (client.Offline && !changingLevel) GUI.Label(new Rect(20, 20, 400, 25), "OFFLINE prototype (not logged in)");
        if (!showPanel || changingLevel || PadOpen) return;
        var s = Count > 0 ? Get(view) : null;
        GUI.Label(new Rect(20, 45, 900, 30), $"Timer: {client.Elapsed:0.00}s   {(client.Waiting ? "(waiting for server)" : "")}   {s?.mode}");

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
        GUILayout.Label("Signs or keys: Space, ← →");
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
}
