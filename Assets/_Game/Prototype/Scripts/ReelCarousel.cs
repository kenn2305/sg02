using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class ReelCarousel : MonoBehaviour
{
    [Header("References")]
    [Tooltip("ReelServerClient component (usually on the same object)")]
    [SerializeField] ReelServerClient client;
    [Tooltip("Reel model: drag ToyReel.fbx here")]
    [SerializeField] GameObject reelPrefab;

    [Header("Box models")]
    [Tooltip("Looks of a normal box: one is picked at random for each box, they all play the same")]
    [SerializeField] GameObject[] normalBoxes;
    [Tooltip("Looks of a Debuff box (from level 3)")]
    [SerializeField] GameObject[] debuffBoxes;
    [Tooltip("Looks of a Boss box (every 5th level)")]
    [SerializeField] GameObject[] bossBoxes;
    [Tooltip("Special box")]
    [SerializeField] GameObject specialBox;
    [Tooltip("Super Special box")]
    [SerializeField] GameObject superBox;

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
    [Tooltip("How far above the box centre the name of a special box is drawn")]
    [SerializeField] float labelRise = 2.3f;

    [Header("Health and tokens")]
    [Tooltip("The toy board with the health bar, token cells, time and SKIP")]
    [SerializeField] ToyHud hud;
    [Tooltip("Daubed letter sheet used for screen messages")]
    [SerializeField] Texture2D letters;

    [Header("Cheat")]
    [Tooltip("Editor and development builds only: type SAIGAME to clear the level, F1 opens God mode")]
    [SerializeField] bool cheats = true;

    int Half => sideCount + 1;
    float MaxDist => sideCount + 1f;
    static readonly string[] Names = { "Many Eyes", "Stitched Bear", "Fang Bunny", "Evil Sun", "Spider", "Crying Ghost", "Broken Heart", "Slashed Smile" };

    // pool[slot][model]: a box is built the first time its look is needed
    ReelView[][] pool;
    // the kinds the player is looking at: only changes when a stop result is not a level change
    JObject kinds;
    // box number -> animation of a box that just changed kind (a Special dropping, a Super bursting out...)
    readonly Dictionary<long, Appear> appear = new();
    long pendingSpecial = -1;
    float shakeUntil, shakeAmp;
    Vector3 homePosition;
    readonly List<Toast> toasts = new();

    class Appear { public float start; public string kind; public int from; public bool hit; }
    struct Toast { public string text; public Color color; public float at, life; }
    // the name above a special box: drawn as screen text, so a hopping box never moves it
    struct Label { public string text; public Color color; public Vector3 world; public float scale, alpha; }
    readonly List<Label> labels = new();
    readonly List<GameObject> models = new();
    int[] normalIds, debuffIds, bossIds, specialIds, superIds;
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
    long clearedLevel;
    bool changingLevel, levelReady;
    float diedAt = -100f;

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
        homePosition = transform.localPosition;
        cam = Camera.main;
        cam.backgroundColor = background;
        baseRot = Quaternion.Euler(rotationFix);
        normalIds = Register(normalBoxes);
        debuffIds = Register(debuffBoxes);
        bossIds = Register(bossBoxes);
        specialIds = Register(specialBox != null ? new[] { specialBox } : null);
        superIds = Register(superBox != null ? new[] { superBox } : null);
        pool = new ReelView[Half * 2 + 1][];
        for (int k = 0; k < pool.Length; k++) pool[k] = new ReelView[models.Count];
        burst = new GameObject("ToyBurst").AddComponent<ToyBurst>();
        burst.Init(reelPrefab.GetComponentInChildren<Renderer>().sharedMaterial);
        board.Init(reelPrefab, cam, baseRot, background);
        numbers = new ToyNumber[pool.Length];
        for (int k = 0; k < numbers.Length; k++) numbers[k] = new ToyNumber("BoxLabel", board.DigitSheet, transform, numberSize, 2.2f, -50);
        if (pad != null) pad.Init(cam, board.DigitSheet, TryJump);
        ToyFont.Sheet = letters;
        if (hud != null) hud.Init(cam);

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
        client.OnActionResult += OnAction;
        client.OnDebugResult += _ => SyncState();     // God mode can change the kind of a box
    }

    // model ids for a list of looks; an empty list falls back to the normal box
    int[] Register(GameObject[] list)
    {
        if (list == null || list.Length == 0 || System.Array.TrueForAll(list, g => g == null)) list = new[] { reelPrefab };
        var ids = new List<int>();
        foreach (var g in list)
        {
            if (g == null) continue;
            int id = models.IndexOf(g);
            if (id < 0) { models.Add(g); id = models.Count - 1; }
            ids.Add(id);
        }
        return ids.ToArray();
    }

    string KindAt(long i) => (string)kinds?[i.ToString()];
    bool IsSpecialBox(long i) => KindAt(i) == "special" || KindAt(i) == "super";

    // which look a box of this kind has: a hash of level and number picks one inside the kind's set
    int ModelOf(long i, string kind)
    {
        int[] set;
        switch (kind)
        {
            case "boss": set = bossIds; break;
            case "debuff": set = debuffIds; break;
            case "super": set = superIds; break;
            case "special": set = specialIds; break;
            default: set = normalIds; break;
        }
        ulong h = (ulong)i * 11400714819323198485UL ^ (ulong)levelNumber * 14029467366897019727UL;
        h ^= h >> 31;
        return set[(int)((h >> 20) % (ulong)set.Length)];
    }

    // a Special box the player has rolled keeps its look for the rest of the level
    readonly Dictionary<long, string> keptKind = new Dictionary<long, string>();
    string ShowKind(long i) => KindAt(i) ?? (keptKind.TryGetValue(i, out var k) ? k : null);

    int ModelFor(long i) => ModelOf(i, ShowKind(i));

    static int FacesOf(string kind)
    {
        switch (kind)
        {
            case "boss": return 3;
            case "debuff": case "special": case "super": return 5;
            default: return 8;
        }
    }

    // the baked normal boxes draw their 8 pictures in another order than the original reel (and the target board)
    const int BakedShift = 6;

    ReelView ViewAt(int slot, int model)
    {
        var v = pool[slot][model];
        if (v == null) v = pool[slot][model] = new ReelView(models[model], transform, cam, baseRot, Array.IndexOf(normalIds, model) >= 0 ? BakedShift : 0);
        return v;
    }

    void HideSlot(int slot)
    {
        foreach (var v in pool[slot]) v?.Hide();
    }

    void OnDestroy() { click?.Dispose(); key?.Dispose(); left?.Dispose(); right?.Dispose(); }

    void BuildLevel()
    {
        levelNumber = client.Level;
        kinds = client.Kinds;
        appear.Clear();
        keptKind.Clear();
        pendingSpecial = -1;
        levelCount = client.ReelCount;
        levelTarget = client.Target;
        reels.Clear();
        burst.Clear();
        movedAt = -100f;
        ReadSolved();
        // a box still missed on the server (closed while out of health) shows its wrong result
        if (client.LastMiss >= 0 && client.LastMiss < Count) Get(client.LastMiss).SetWrong();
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
            // a Special box on a solved box still spins: it can be rolled
            if (!IsSpecialBox(i) && client.Done?[i.ToString()] != null) r.SetDone(levelTarget);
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

    SignButton SignAt(Vector2 screen)
    {
        if (OverGodPanel(screen) || !Physics.Raycast(cam.ScreenPointToRay(screen), out var hit)) return null;
        return hit.collider.GetComponentInParent<SignButton>();
    }

    void OnClick(InputAction.CallbackContext c)
    {
        if (Pointer.current == null) return;
        if (PadOpen) { pad.Click(Pointer.current.position.ReadValue()); return; }
        if (Blocked) return;
        var screen = Pointer.current.position.ReadValue();
        if (hud != null && !OverGodPanel(screen) && Physics.Raycast(cam.ScreenPointToRay(screen), out var hit) && hud.IsSkip(hit.collider))
        {
            if (IsSpecialBox(view) && client.Hp > 0)
            {
                if (CanSkipSpecial) { if (client.SkipSpecial(view)) pendingSpecial = view; }
                else hud.Deny();
            }
            else if (CanUseTokens) UseTokens(); else hud.Deny();
            return;
        }
        var sign = SignAt(screen);
        if (sign != null) Activate(sign.Kind, ReelServerClient.FromInputTime(c.time));
    }

    // spends a full token bar: the missed box counts as solved and health comes back
    void UseTokens()
    {
        if (!CanUseTokens) return;
        if (!client.SkipWithTokens(frontier)) return;
        if (view != frontier) Move(frontier - view);
    }

    // a full bar passes a missed box, or a Debuff box in play
    bool CanUseTokens => !Blocked && !client.Waiting && client.TokenBarFull
                         && ((client.LastMiss >= 0 && client.LastMiss == frontier)
                             || (KindAt(frontier) == "debuff" && Get(frontier).mode == ReelState.Mode.Spin));

    bool CanSkipSpecial => !Blocked && !client.Waiting && client.Hp > 0 && IsSpecialBox(view);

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
            case SignButton.Action.Stop:
                // a Special box can be rolled wherever it is, done or not
                if (IsSpecialBox(view)) return !client.Waiting && client.Hp > 0;
                return !client.Waiting && client.Hp > 0 && view == frontier
                                                && client.LastMiss != view && Get(view).mode == ReelState.Mode.Spin;
            case SignButton.Action.Jump: return pad != null;
            default: return !client.Waiting && client.Hp > 0 && Get(view).mode == ReelState.Mode.Wrong;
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
            case SignButton.Action.Stop: TryStop(); break;
            case SignButton.Action.Jump: pad.Open(Count, lastSolved); break;
            default: client.Reroll(view); break;
        }
    }

    void TryStop()
    {
        if (IsSpecialBox(view))
        {
            if (!client.RollSpecial(view)) return;
            var s = Get(view);
            s.StartSpin();
            s.BeginStop();
            pendingSpecial = view;
            return;
        }
        if (!client.StopReel(view)) return;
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
        var effect = o["effect"] as JObject;
        if (pending >= 0)
        {
            var r = Get(pending);
            string kind = (string)o["kind"];
            r.style = kind == "boss" ? ReelState.Style.Boss : kind == "debuff" ? ReelState.Style.Debuff : ReelState.Style.Normal;
            r.Land((int)o["symbol"], (bool)o["correct"]);
            if ((bool)o["correct"]) MarkSolved(pending);
        }
        pending = -1;
        bool dead = o["dead"] != null && (bool)o["dead"];
        if (dead) diedAt = Time.unscaledTime;
        if (effect != null) ShowEffect(effect, (string)o["kind"] == "boss");
        if (o["haunted_roll"] != null && (bool)o["haunted_roll"]) Say("HAUNTED! ROLL AGAIN", new Color(0.8f, 0.5f, 1f));
        else if (Cleansed(o) > 0) Say("CLEANSE -" + Cleansed(o),new Color(0.6f, 0.95f, 0.3f));
        bool leaving = (bool)o["level_clear"] || dead;
        // a death goes through the same zoom as a level change, back to level 1
        if (leaving)
        {
            clearedLevel = levelNumber;
            lastReel = landed;
            clearScheduled = false;
        }
        else SyncState();
    }

    static int Cleansed(JObject o) => o["cleansed"] != null ? (int)o["cleansed"] : 0;

    void OnAction(JObject o)
    {
        long reel = frontier;
        bool leaving = (bool)o["level_clear"];
        switch ((string)o["action"])
        {
            case "reroll":
                if (reels.TryGetValue(reel, out var r)) r.Respin();
                break;
            case "skip":
                PlaySolved(reel);
                // the player is looking at the box that was just passed: go on to the next one
                if (!(bool)o["level_clear"] && view == reel && reel + 1 < Count) Move(1);
                burst.Play(transform.TransformPoint(new Vector3(0f, 0.2f, -1.7f)));
                if (leaving)
                {
                    clearedLevel = levelNumber;
                    lastReel = -1;
                    clearScheduled = false;
                }
                break;
            case "special_roll":
                var info = (JObject)o["special"];
                long box = pendingSpecial;
                pendingSpecial = -1;
                if (box >= 0)
                {
                    keptKind[box] = KindAt(box);
                    Get(box).Land((int)info["face"], true);
                    MarkSolved(box);
                }
                if (info["solved"] is JArray freed)
                    foreach (var b in freed) PlaySolved((long)b["box"] - 1);
                ShowReward(info);
                if (Cleansed(info) > 0) Say("CLEANSE -" + Cleansed(info),new Color(0.6f, 0.95f, 0.3f));
                if (leaving)
                {
                    clearedLevel = levelNumber;
                    lastReel = box;
                    clearScheduled = false;
                }
                break;
            case "special_skip":
                long skipped = pendingSpecial;
                pendingSpecial = -1;
                if (skipped >= 0)
                {
                    keptKind[skipped] = KindAt(skipped);
                    Get(skipped).Land(0, true);      // the Special stops where it is and stays
                    MarkSolved(skipped);
                }
                Say("SKIP +" + (int)((JObject)o["special"])["gold"] + " GOLD", new Color(1f, 0.82f, 0.3f));
                if (leaving)
                {
                    clearedLevel = levelNumber;
                    lastReel = skipped;
                    clearScheduled = false;
                }
                break;
        }
        if (!leaving) SyncState();
    }

    // a box finished without being stopped: it jumps like a solved one
    void PlaySolved(long i)
    {
        var r = Get(i);
        r.style = ReelState.Style.Normal;
        r.SetDone(levelTarget);
        r.resultAt = Time.time;
        MarkSolved(i);
    }

    // takes in what the server changed behind the boxes: boxes finished for free, boxes that changed kind
    void SyncState()
    {
        if (client.Done != null)
            foreach (var p in client.Done.Properties())
            {
                if (!long.TryParse(p.Name, out long i) || solved.Contains(i)) continue;
                MarkSolved(i);
                var r = Get(i);
                if (r.mode == ReelState.Mode.Spin || r.mode == ReelState.Mode.Slow) r.SetDone(levelTarget);
            }

        var before = kinds;
        kinds = client.Kinds;
        var all = new HashSet<string>();
        if (before != null) foreach (var p in before.Properties()) all.Add(p.Name);
        if (kinds != null) foreach (var p in kinds.Properties()) all.Add(p.Name);
        foreach (var name in all)
        {
            long i = long.Parse(name);
            string was = (string)before?[name], now = (string)kinds?[name];
            if (was == now) continue;
            bool special = now == "special" || now == "super", wasSpecial = was == "special" || was == "super";
            // a Super Special bursts out of the box it replaces; a plain Special drops in
            string how = special && wasSpecial || now == "super" ? "explode" : special ? "drop" : now == "debuff" || now == "boss" ? "pop" : wasSpecial ? "vanish" : null;
            if (how == "vanish" && keptKind.ContainsKey(i)) how = null;   // a rolled Special stays
            if (how == "drop") Get(i).StartSpin();                        // it spins on arrival so it can be stopped
            if (how != null) appear[i] = new Appear { start = Time.time, kind = how, from = ModelOf(i, was) };
        }
    }

    void Shake(float seconds, float amount)
    {
        shakeUntil = Time.time + seconds;
        shakeAmp = amount;
    }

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

    long lastReel = -1;
    bool clearScheduled;

    void WatchLevelClear()
    {
        if (clearedLevel <= 0 || clearScheduled || changingLevel) return;
        bool landed = lastReel < 0 || !reels.TryGetValue(lastReel, out var r)
                      || r.mode == ReelState.Mode.Correct || r.mode == ReelState.Mode.Wrong;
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
        UpdateGodMode();
        float dt = Time.deltaTime;
        labels.Clear();
        transform.localPosition = homePosition + (Time.time < shakeUntil ? (Vector3)(UnityEngine.Random.insideUnitCircle * shakeAmp) : Vector3.zero);
        toasts.RemoveAll(t => Time.unscaledTime - t.at > t.life);
        foreach (var r in reels.Values) r.Tick(dt, spinSpeed, slowSpeed);
        CheckLandings();
        WatchLevelClear();
        UpdateSigns();
        if (Count > 0)
        {
            board.SetInfo(levelNumber, view + 1);
            board.SetTarget(levelTarget);
        }
        if (hud != null && Count > 0)
        {
            hud.Show(client.Hp, client.HpMax, client.Tokens, client.TokenCap, client.Gold, CanUseTokens || CanSkipSpecial);
        }

        if (Loading)
        {
            for (int s = 0; s < pool.Length; s++) HideSlot(s);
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
            long i = baseIdx + k;
            float x = k - frac, d = Mathf.Abs(x);
            var number = numbers[k + h];
            if (i < 0 || i >= Count || d >= MaxDist) { HideSlot(k + h); number.root.gameObject.SetActive(false); continue; }
            var r = Get(i);
            float near = sideCount > 0 ? Mathf.Clamp01(d / sideCount) : 1f;
            float bright = Mathf.Lerp(1f, farBrightness, Mathf.SmoothStep(0, 1, near));
            float alpha = 1f - Mathf.SmoothStep(0, 1, d - sideCount);
            var pos = new Vector3(x * spacing, 0, d * d * sideDepth);
            float scale = Mathf.Lerp(1f, sideScale, near);
            if (i > frontier) bright *= 0.7f;
            r.faces = FacesOf(ShowKind(i));
            var pose = ReelAnim.Evaluate(r, Time.time);
            // a bouncing box hops until it is rolled, then settles smoothly
            bool hopping = client.BounceReel == i && r.mode == ReelState.Mode.Spin && !changingLevel && !appear.ContainsKey(i);
            r.bounceWeight = Mathf.MoveTowards(r.bounceWeight, hopping ? 1f : 0f, dt * 6f);
            if (r.bounceWeight > 0f) ReelAnim.Bounce(ref pose, Time.time + r.phase * 0.13f, r.bounceWeight);
            ReelAnim.Slide(ref pose, Time.time - movedAt, moveDir, 1f - Mathf.Clamp01(d));

            int model = ModelFor(i), other = -1;
            var otherPose = pose;
            if (appear.TryGetValue(i, out var ap))
            {
                float t = Time.time - ap.start;
                var spot = transform.TransformPoint(pos + new Vector3(0f, 0.3f, -1.5f));
                switch (ap.kind)
                {
                    case "drop":     // the new box falls on the old one and crushes it
                        if (t > 1.5f) appear.Remove(i);
                        else if (t < 0.55f) { other = ap.from; ReelAnim.Fall(ref pose, t / 0.55f); }
                        else
                        {
                            if (!ap.hit) { ap.hit = true; burst.Play(spot); Shake(0.5f, 0.14f); }
                            ReelAnim.Thud(ref pose, t - 0.55f);
                        }
                        break;
                    case "explode":  // the Special shakes harder and harder, then bursts into a Super Special
                        if (t > 1.9f) appear.Remove(i);
                        else if (t < 1.1f) { model = ap.from; ReelAnim.Rage(ref pose, t / 1.1f, Time.time); }
                        else
                        {
                            if (!ap.hit) { ap.hit = true; burst.Play(spot); Shake(0.7f, 0.2f); }
                            ReelAnim.Pop(ref pose, t - 1.1f);
                        }
                        break;
                    case "vanish":   // a used Special shrinks away
                        if (t > 0.4f) appear.Remove(i);
                        else
                        {
                            if (!ap.hit) { ap.hit = true; burst.Play(spot); }
                            model = ap.from;
                            ReelAnim.Vanish(ref pose, t / 0.4f, Time.time);
                        }
                        break;
                    default:         // a box turned into a Debuff box
                        if (t > 0.6f) appear.Remove(i);
                        else ReelAnim.Pop(ref pose, t);
                        break;
                }
            }
            for (int m = 0; m < models.Count; m++)
                if (m != model && m != other) pool[k + h][m]?.Hide();
            if (other >= 0) ViewAt(k + h, other).Show(r.offset, r.phase, pos, x * sideYaw, scale, bright, alpha, baseRot, background, otherPose);
            ViewAt(k + h, model).Show(r.offset, r.phase, pos, x * sideYaw, scale, bright, alpha, baseRot, background, pose);
            ShowNumber(number, i + 1, r.mode, i > frontier, pos, x * sideYaw, scale, bright, alpha, 1f - Mathf.Clamp01(d));
            string name = NameOf(KindAt(i), out var nameColor);
            if (name != null && d < 2f)
                labels.Add(new Label { text = name, color = nameColor, scale = scale, alpha = alpha * (1f - Mathf.Clamp01(d - 1f)),
                    world = transform.TransformPoint(pos + Quaternion.Euler(0, x * sideYaw, 0) * new Vector3(0f, labelRise, -1.2f) * scale) });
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
        if (Loading) { DrawLoading(); DrawGodMode(); return; }
        DrawMessages();
        DrawGodMode();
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
