using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class ReelCarousel : MonoBehaviour
{
    [Header("References")]
    [Tooltip("ReelServerClient component (usually on the same object)")]
    [SerializeField] private ReelServerClient client;
    [Tooltip("Reel model: drag ToyReel.fbx here")]
    [SerializeField] private GameObject reelPrefab;
    [SerializeField] private Texture jackpotIcons;

    [Header("Box models")]
    [Tooltip("Looks of a normal box: one is picked at random for each box, they all play the same")]
    [SerializeField] private GameObject[] normalBoxes;
    [Tooltip("Looks of a Debuff box (from level 3)")]
    [SerializeField] private GameObject[] debuffBoxes;
    [Tooltip("Looks of a Boss box (every 5th level)")]
    [SerializeField] private GameObject[] bossBoxes;
    [Tooltip("Special box")]
    [SerializeField] private GameObject specialBox;
    [Tooltip("Super Special box")]
    [SerializeField] private GameObject superBox;
    [Tooltip("A fake Special after it was rolled or skipped")]
    [SerializeField] private GameObject imposterBox;

    [Header("Layout")]
    [Tooltip("Distance between two boxes (meters)")]
    [SerializeField] private float spacing = 2.6f;
    [Tooltip("Boxes further from the center are pushed further back")]
    [SerializeField] private float sideDepth = 0.35f;
    [Tooltip("Inward tilt of the side boxes (degrees per slot)")]
    [SerializeField] private float sideYaw = -12f;
    [Tooltip("Slide speed when snapping to a box: higher = faster")]
    [SerializeField] private float slideSharpness = 10f;
    [Tooltip("Extra rotation if the box faces backwards or lies on its back")]
    [SerializeField] private Vector3 rotationFix = Vector3.zero;

    [Header("Motion")]
    [Tooltip("Spin speed (symbols per second)")]
    [SerializeField] private float spinSpeed = 10f;
    [Tooltip("Seconds to wait after the last reel lands before zooming into the target board")]
    [SerializeField] private float levelDelay = 0.5f;
    [Tooltip("Shortest time (seconds) the Loading screen stays up, so it never just flickers")]
    [SerializeField] private float minLoadingTime = 0.6f;

    [Header("Display")]
    [Tooltip("Boxes shown on each side of the center box (1 = center + one neighbour each side)")]
    [SerializeField, Range(0, 3)] private int sideCount = 2;
    [Tooltip("Background color: side boxes fade toward this color")]
    [SerializeField] private Color background = new Color(0.06f, 0.05f, 0.09f);
    [Tooltip("Brightness of the outermost visible box (0 = fully dark)")]
    [SerializeField, Range(0, 1)] private float farBrightness = 0.45f;
    [Tooltip("Size of the outermost visible box compared to the center box")]
    [SerializeField, Range(0.5f, 1f)] private float sideScale = 0.85f;

    [Header("Input")]
    [Tooltip("Longest slide (in slots) when jumping far away")]
    [SerializeField] private float maxJumpSlide = 3f;

    [Header("Sign Buttons")]
    [Tooltip("PREV, STOP/REROLL (one two-faced sign) and NEXT signs in the scene")]
    [SerializeField] private SignButton[] signs;
    private PlayContext playContext;

    [Header("Target Board")]
    [Tooltip("Board that shows the target, level and box number")]
    [SerializeField] private TargetBoard board;

    [Header("Jump Pad")]
    [Tooltip("Keypad opened by the JUMP sign")]
    [SerializeField] private JumpPad pad;

    [Header("Box Numbers")]
    [Tooltip("Height of the number under each box")]
    [SerializeField] private float numberSize = 0.4f;
    [Tooltip("How far below the middle of a box the number sits")]
    [SerializeField] private float numberDrop = 1.55f;
    [Tooltip("How far above the box centre the name of a special box is drawn")]
    [SerializeField] private float labelRise = 2.3f;

    [Header("Health and tokens")]
    [Tooltip("The toy board with the health bar, token cells, time and SKIP")]
    [SerializeField] private ToyHud hud;
    [Tooltip("Daubed letter sheet used for screen messages")]
    [SerializeField] private Texture2D letters;

    [Header("Cheat")]
    [Tooltip("Editor and development builds only: type SAIGAME to clear the level, F1 opens God mode")]
    [SerializeField] private bool cheats = true;

    private readonly LevelBoxes boxes = new();
    private readonly DisplayStats stats = new();
    private readonly ScreenShake shake = new();
    private readonly ScreenFlash flash = new();
    private readonly Toasts toasts = new();

    private Camera cam;
    private Vector3 homePosition;
    private ToyBurst burst;
    private CarouselCursor cursor;
    private BoxArrivals arrivals;
    private CarouselView view;
    private ScreenText text;
    private LoadingScreen loading;
    private Stage stage;
    private PresentationQueue queue;
    private ReplyDirector director;
    private LevelTransition transition;
    private PlayerActions actions;
    private PlayGate gate;
    private SkipControl skip;
    private readonly PendingBox pending = new();
    private GodModePanel god;
    private CheatCode cheat;
    private ReelInput input;
    private CardRack rack;
    private BoxCounts counts;
    private float diedAt = -100f;

    private bool PadOpen => pad != null && pad.IsOpen;
    private bool Blocked => transition.Running || loading.Active || PadOpen;
    private bool CheatsAllowed => cheats && (Application.isEditor || Debug.isDebugBuild);
    private float Lit => board.TextLight;

    private void Awake()
    {
        homePosition = transform.localPosition;
        cam = Camera.main;
        cam.backgroundColor = background;
        BuildScene();
        BuildGame();
        rack = new CardRack(cam, client);
        counts = new BoxCounts(cam);
        stage.CardFired = rack.Pulse;
        Listen();
    }

    private void BuildScene()
    {
        var baseRotation = Quaternion.Euler(rotationFix);
        burst = new GameObject("ToyBurst").AddComponent<ToyBurst>();
        burst.Init(reelPrefab.GetComponentInChildren<Renderer>().sharedMaterial);
        board.Init(reelPrefab, cam, baseRotation, background);
        ToyFont.Sheet = letters;
        if (hud != null) hud.Init(cam);

        var models = new BoxModels(reelPrefab, transform, cam, baseRotation) { TargetTexture = jackpotIcons };
        models.Register(BoxModelSet.Normal, normalBoxes);
        models.Register(BoxModelSet.MiniBoss, debuffBoxes);
        models.Register(BoxModelSet.Boss, bossBoxes);
        models.Register(BoxModelSet.Special, specialBox);
        models.Register(BoxModelSet.Super, superBox);
        models.Register(BoxModelSet.Imposter, imposterBox != null ? imposterBox : specialBox);

        cursor = new CarouselCursor(boxes, maxJumpSlide);
        arrivals = new BoxArrivals(boxes, models, shake, burst);
        text = new ScreenText(cam);
        var layout = new CarouselLayout(spacing, sideDepth, sideYaw, sideCount, sideScale,
                                        farBrightness, background, baseRotation, numberDrop, labelRise);
        view = new CarouselView(layout, transform, boxes, cursor, models, arrivals, stats, text, board.DigitSheet, numberSize);
        if (pad != null) pad.Init(cam, board.DigitSheet, cursor.TryJump);
    }

    private void BuildGame()
    {
        loading = new LoadingScreen(client, background, minLoadingTime);
        stage = new Stage(boxes, cursor, arrivals, burst, flash, toasts, shake, stats,
                          () => transform.TransformPoint(new Vector3(0f, 0.2f, -1.7f)), sideCount);
        queue = new PresentationQueue(() => stage.Settle(client.State));
        director = ReplyDirector.For(stage, queue, client.State, Leave);
        transition = new LevelTransition(this, board, burst, client, ClosePad, loading.Begin);
        gate = new PlayGate(() => Blocked, queue, client);
        var context = new PlayContext(gate, client, boxes, cursor, pending);
        playContext = context;
        actions = new PlayerActions(context, signs, board, pad);
        skip = new SkipControl(context, hud);
        god = new GodModePanel(client, boxes, cursor, actions, gate, skip, SkipLevel, loading.Begin);
        cheat = new CheatCode(SkipLevel, Key.S, Key.A, Key.I, Key.G, Key.A, Key.M, Key.E);
        input = new ReelInput(OnClick, actions.Tap,
            () => actions.Activate(SignButton.Action.Prev), () => actions.Activate(SignButton.Action.Next));
    }

    private void Listen()
    {
        client.OnStarted += BuildLevel;
        client.OnStopResult += reply => director.Stop(reply, pending.Take());
        client.OnActionResult += reply => director.Action(reply, pending.Take());
        client.OnDebugResult += OnDebug;
        client.OnFailed += Reload;
    }

    private void OnDestroy() => input?.Dispose();

    private void BuildLevel()
    {
        queue.Clear();
        pending.Take();
        arrivals.Clear();
        burst.Clear();
        boxes.Build(client.State);
        stats.Snap(client.State);
        cursor.Reset();
        ClosePad();
        transition.LevelArrived();
        loading.Done();
    }

    private void ClosePad()
    {
        if (pad != null) pad.Close();
    }

    private void Reload()
    {
        queue.Clear();
        pending.Take();
        loading.Begin();
        client.ContinueToNextLevel();
    }

    private void OnDebug(JObject _) => stage.Settle(client.State);

    private void Leave(bool dead)
    {
        if (dead) diedAt = Time.unscaledTime;
        transition.Start(client.ContinueToNextLevel, levelDelay, !dead);
    }

    private void SkipLevel()
    {
        if (!gate.Idle || boxes.Level >= ReelRules.MaxLevel) return;
        long next = boxes.Level + 1;
        transition.Start(() => client.SetLevel(next), 0f);
    }

    private SignButton SignAt(Vector2 screen)
    {
        if (OverPanel(screen) || !Physics.Raycast(cam.ScreenPointToRay(screen), out var hit)) return null;
        return hit.collider.GetComponentInParent<SignButton>();
    }

    private bool OverPanel(Vector2 screen) => !PadOpen && god.Covers(screen);

    private void OnClick(Vector2 screen)
    {
        if (PadOpen)
        {
            pad.Click(screen);
            return;
        }
        if (transition.ShopOpen)
        {
            transition.ClickShop(screen);
            return;
        }
        if (Blocked) return;
        if (hud != null && !OverPanel(screen) && Physics.Raycast(cam.ScreenPointToRay(screen), out var hit) && hud.IsSkip(hit.collider))
        {
            skip.Press();
            return;
        }
        var sign = SignAt(screen);
        if (sign != null) actions.Activate(sign.Kind);
    }

    private void UpdateSigns()
    {
        if (signs == null) return;
        SignButton under = null;
        var pointer = Pointer.current;
        if (pointer != null && !Blocked && (!(pointer is Touchscreen) || pointer.press.isPressed))
            under = SignAt(pointer.position.ReadValue());
        foreach (var sign in signs)
        {
            if (sign == null) continue;
            sign.gameObject.SetActive(!transition.ShopOpen);      // they would stick out under the shop board
            sign.SetFlipped(boxes.Count > 0 && playContext.ViewedReel.Mode == ReelMode.Wrong);   // the STOP sign turns into REROLL on a missed box
            sign.SetUsable(actions.CanUse(sign.Kind));
            sign.SetHovered(sign == under);
        }
    }

    private void Update()
    {
        if (CheatsAllowed)
        {
            cheat.Read();
            god.Update();
        }
        float dt = Time.deltaTime;
        text.Labels.Clear();
        transform.localPosition = homePosition + shake.Offset;
        toasts.Prune();
        foreach (var reel in boxes.Reels) reel.Tick(dt, spinSpeed);
        queue.Tick();
        UpdateSigns();
        if (boxes.Count > 0)
        {
            board.SetInfo(boxes.Level, cursor.View + 1);
            board.SetTarget(boxes.Target);
            if (hud != null)
                hud.Show(stats.Hp, stats.HpMax, stats.Tokens, stats.TokenCap, stats.Gold, skip.Available);
        }

        rack.Show(client.State, !Blocked && boxes.Count > 0);
        bool counted = !Blocked && boxes.Count > 0 && CheatsAllowed;
        counts.Show(counted ? BoxCounter.Count(boxes.Count, boxes.Kinds, boxes.Solved) : null, Lit);

        if (loading.Active)
        {
            view.Hide();
            return;
        }
        cursor.Slide(slideSharpness, dt);
        view.Draw(dt, transition.Running);
    }

    private void OnGUI()
    {
        if (loading.Active) loading.Draw();
        else DrawMessages();
        if (CheatsAllowed && !PadOpen) god.Draw();
    }

    private void DrawMessages()
    {
        text.SetLight(Lit);
        flash.Draw(Lit);
        text.DrawLabels();
        if (transition.Running && Time.unscaledTime - diedAt < 6f) text.DrawDied();
        if (!PadOpen && !transition.Running && stats.Hp <= 0 && boxes.Count > 0) text.DrawOutOfHealth();
        toasts.Draw(Lit);
        if (PadOpen) return;
        text.DrawCurses(stats);
        if (client.Offline) text.DrawOffline();
    }
}
