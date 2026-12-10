using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class TargetBoard : MonoBehaviour
{
    private const float RestDepth = -2.8f, DimDepth = -1.9f, TextFade = 8f;

    [Tooltip("Sheet with the glyphs 0123456789/ in equal cells")]
    [SerializeField] private Texture2D digits;

    [Header("Layout (board space)")]
    [SerializeField] private Vector3 drumPosition = new Vector3(0f, -0.14f, 0.68f);
    [SerializeField] private float drumScale = 0.55f;
    [SerializeField] private Vector3 levelPosition = new Vector3(-1.45f, 0.05f, -0.09f);
    [SerializeField] private Vector3 boxPosition = new Vector3(1.45f, 0.05f, -0.09f);
    [SerializeField] private float digitHeight = 0.46f;
    [SerializeField] private float numberWidth = 1.3f;

    [Header("Zoom")]
    [SerializeField] private Vector3 zoomPosition = new Vector3(0f, 0.1f, -6.8f);
    [SerializeField] private float zoomDuration = 0.75f;
    [Tooltip("How black everything behind the board gets while zoomed in")]
    [SerializeField, Range(0f, 1f)] private float blackout = 1f;
    [SerializeField] private float spinSpeed = 14f;
    [SerializeField] private float landDuration = 2f;

    [Header("Shop")]
    [Tooltip("Shop_Board.fbx: the sign that drops down between levels")]
    [SerializeField] private GameObject shopPrefab;
    [Tooltip("Sym_SHOP mesh shown on one drum face while the shop is open")]
    [SerializeField] private Mesh shopSymbol;
    [SerializeField] private Material[] shopSymbolMaterials;

    private ShopBoard shop;
    private int shopFace = -1;

    private Camera cam;
    private Quaternion drumRot;
    private Color background;
    private ReelView drum;
    private ToyNumber level, box;
    private float levelPunchAt = -10f, hintUntil = -10f;
    private long hintBox;
    private string levelText;
    private SpriteRenderer dim;
    private Vector3 homePosition, homeScale;
    private float zoom;
    private double offset;
    private bool spinning, freeSpin;
    private float landedAt = -10f;

    public Texture2D DigitSheet => digits;

    public float TextLight => 1f - Mathf.Clamp01(zoom * TextFade);

    private float Darkness => blackout * Mathf.SmoothStep(0f, 1f, zoom * 1.5f);

    public Vector3 WindowPosition => transform.TransformPoint(new Vector3(0f, drumPosition.y, -0.3f));

    public void Init(GameObject reelPrefab, Camera camera, Quaternion baseRot, Color bg)
    {
        cam = camera;
        drumRot = baseRot;
        background = bg;
        homePosition = transform.position;
        homeScale = transform.localScale;

        var slot = new GameObject("TargetDrum").transform;
        slot.SetParent(transform, false);
        slot.localPosition = drumPosition;
        drum = new ReelView(reelPrefab, slot, cam, baseRot);
        var drumRoot = FindDeep(drum.Root, "Drum");
        foreach (var r in drum.Root.GetComponentsInChildren<Renderer>(true))
            if (!r.transform.IsChildOf(drumRoot)) r.enabled = false;

        level = new ToyNumber("LevelNumber", digits, transform, digitHeight, numberWidth);
        level.Root.localPosition = levelPosition;
        box = new ToyNumber("BoxNumber", digits, transform, digitHeight, numberWidth);
        box.Root.localPosition = boxPosition;
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

        var white = Texture2D.whiteTexture;
        dim = new GameObject("TargetDim").AddComponent<SpriteRenderer>();
        dim.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        dim.transform.position = new Vector3(0f, 0f, DimDepth);
        dim.transform.localScale = new Vector3(60f, 40f, 1f);
        dim.enabled = false;
    }

    public void SetInfo(long levelNumber, long boxNumber)
    {
        string value = levelNumber.ToString();
        if (level.Set(value, new Color(1f, 0.82f, 0.28f)))
        {
            if (levelText != null) levelPunchAt = Time.time;
            levelText = value;
        }
        if (Time.time < hintUntil) box.Set(hintBox.ToString(), new Color(1f, 0.35f, 0.3f));
        else box.Set(boxNumber.ToString(), Color.white);
    }

    public void ShowHint(long boxNumber)
    {
        hintBox = boxNumber;
        hintUntil = Time.time + 1.2f;
    }

    public void SetTarget(int symbol)
    {
        if (!spinning && shopFace < 0) offset = symbol;
    }

    public bool HasShop => shopPrefab != null && shopSymbol != null && shopSymbolMaterials.Length > 0;

    public bool ShopWaiting => shop != null && shop.Waiting;

    public void ShopClick(Vector2 screen) => shop?.Click(screen);

    public IEnumerator EnterShop()
    {
        shop ??= MakeShop();
        StartSpin();
        yield return new WaitForSeconds(0.5f);
        shopFace = (int)(((long)System.Math.Round(offset) + 4) % 8 + 8) % 8;
        drum.Reface(shopFace, shopSymbol, shopSymbolMaterials);
        yield return SpinTo(shopFace);
        yield return shop.Drop();
    }

    public Action ShopReroll;

    public ILevelRequests Cards;

    private ShopBoard MakeShop() => new ShopBoard(shopPrefab, cam, digits) { Cards = Cards, RerollRequested = () => ShopReroll?.Invoke() };

    public void ShopInfo(RunState state) => (shop ??= MakeShop()).SetInfo(state);

    public void ShopPoke(bool bought) => shop?.Poke(bought);

    public IEnumerator LeaveShop(Action tick)
    {
        yield return shop.Wait(tick);
        yield return shop.Rise();
    }

    public void ReleaseShopFace()
    {
        if (shopFace < 0) return;
        drum.Reface(shopFace, null, null);
        shopFace = -1;
    }

    public void StartSpin()
    {
        spinning = true;
        freeSpin = true;
    }

    public void CancelSpin() => spinning = freeSpin = false;

    public IEnumerator SpinTo(int symbol)
    {
        spinning = true;
        freeSpin = false;
        var brake = new DrumBrake(offset, spinSpeed, symbol, 8, landDuration);
        for (float t = Time.deltaTime; t < brake.Duration; t += Time.deltaTime)
        {
            offset = brake.At(t);
            yield return null;
        }
        offset = symbol;
        spinning = false;
        landedAt = Time.time;
    }

    public IEnumerator ZoomIn() => Zoom(1f);
    public IEnumerator ZoomOut() => Zoom(0f);

    private IEnumerator Zoom(float goal)
    {
        float from = zoom;
        for (float t = 0f; t < 1f; t += Time.deltaTime / zoomDuration)
        {
            zoom = Mathf.Lerp(from, goal, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        zoom = goal;
    }

    private void LateUpdate()
    {
        if (drum == null) return;
        float now = Time.time;
        if (freeSpin) offset += spinSpeed * Time.deltaTime;

        float halfWidth = (zoomPosition.z - cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float zoomScale = Mathf.Min(1f, halfWidth / 3f);

        float arc = Mathf.Sin(Mathf.PI * zoom);
        Vector3 eye = cam.transform.position;
        float k = (RestDepth - eye.z) / (homePosition.z - eye.z);
        Vector3 rest = eye + (homePosition - eye) * k;
        transform.position = Vector3.Lerp(rest, zoomPosition, zoom) + new Vector3(0f, 0.2f * arc, 0f);
        transform.localScale = Vector3.Lerp(homeScale * k, Vector3.one * zoomScale, zoom);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.3f) * 0.7f * (1f - zoom) + 6f * arc);

        float l = (now - landedAt) / 0.7f;
        float pop = l < 1f ? Mathf.Sin(l * Mathf.PI * 3f) * (1f - l) : 0f;
        var pose = ReelPose.Rest;
        float glow = 1.35f + (l < 1f ? 1.2f * (1f - l) : 0f);
        pose.Tint = new Color(glow, glow, glow * 0.9f);
        pose.TintAmount = 1f;
        drum.Show(offset, 0, Vector3.zero, 0f, drumScale * (1f + 0.12f * pop), 1f, 1f, drumRot, background, pose);

        dim.enabled = zoom > 0.001f;
        dim.color = new Color(0f, 0f, 0f, Darkness);

        float t = (now - levelPunchAt) / 0.8f;
        level.Root.localScale = Vector3.one * (t < 1f ? 1f + 0.55f * Mathf.Sin(Mathf.PI * t) * (1f - t * 0.5f) : 1f);
        box.Root.localScale = Vector3.one * (now < hintUntil ? 1.2f + 0.15f * Mathf.Sin(now * 18f) : 1f);
    }

    private static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = FindDeep(c, name);
            if (found != null) return found;
        }
        return null;
    }
}
