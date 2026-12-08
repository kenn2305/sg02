using System.Collections.Generic;
using UnityEngine;

public class ToyHud : MonoBehaviour
{
    [Header("Layers (all the same size)")]
    [SerializeField] private Texture2D board;
    [SerializeField] private Texture2D healthFill;
    [SerializeField] private Texture2D tokenFill;
    [SerializeField] private Texture2D skipLit;
    [SerializeField] private Texture2D blood;
    [SerializeField] private Texture2D lowHealthBlood;
    [Tooltip("Glyphs 0123456789/. daubed in dark paint")]
    [SerializeField] private Texture2D inkDigits;

    [Header("Placement")]
    [Tooltip("Width of the whole picture in world units")]
    [SerializeField] private float width = 3.89f;
    [SerializeField] private Vector2 cornerOffset = new Vector2(0.17f, 0f);

    private const float FrameUnits = 4.6f, FrameLift = 0.12f;
    private const float HealthLeft = -1.82f, HealthLength = 2.58f;
    private const float TokenLeft = -1.837f, TokenStep = 0.332f, TokenEnd = -0.02f;
    private const int Cells = 8;

    private Camera cam;
    private float unit, pixelsPerUnit;
    private SpriteRenderer health, tokens, skip, skipBlood, low;
    private ToyNumber healthText, tokenText, goldText;
    private BoxCollider skipArea;
    private readonly Dictionary<long, Sprite> cuts = new Dictionary<long, Sprite>();
    private float shownHealth = -1f, shownCells = -1f;
    private float hurtAt = -10f, healAt = -10f, denyAt = -10f, popAt = -10f, goldAt = -10f;
    private int lastGold = int.MinValue;
    private int lastHealth = -1, lastTokens = -1;
    private bool lit;

    public void Init(Camera camera)
    {
        cam = camera;
        unit = width / FrameUnits;
        pixelsPerUnit = board.width / width;

        Layer("Board", board, -40);
        health = Layer("Health", healthFill, -39);
        tokens = Layer("Tokens", tokenFill, -39);
        skip = Layer("SkipLit", skipLit, -38);
        skipBlood = Layer("Blood", blood, -37);
        low = Layer("LowHealth", lowHealthBlood, -36);

        healthText = Number("HealthText", 1.365f, 0.66f, 0.25f, 0.9f);
        tokenText = Number("TokenText", 1.365f, 0f, 0.27f, 0.9f);
        goldText = Number("TimeText", -0.76f, -0.665f, 0.37f, 1.2f);

        var area = new GameObject("SkipArea");
        area.transform.SetParent(transform, false);
        area.transform.localPosition = Local(0.98f, -0.67f);
        skipArea = area.AddComponent<BoxCollider>();
        skipArea.size = new Vector3(1.78f * unit, 0.52f * unit, 0.1f);
    }

    public bool IsSkip(Collider hit) => hit == skipArea;
    public void Deny() => denyAt = Time.unscaledTime;

    public void Show(int hp, int hpMax, int have, int cap, int gold, bool canSkip)
    {
        float now = Time.unscaledTime;
        if (lastHealth >= 0 && hp < lastHealth) hurtAt = now;
        if (lastHealth >= 0 && hp > lastHealth) healAt = now;
        if (lastTokens >= 0 && have > lastTokens) popAt = now;
        lastHealth = hp;
        lastTokens = have;
        lit = canSkip;

        float healthPart = Mathf.Clamp01(hp / (float)Mathf.Max(1, hpMax));
        float cellPart = Mathf.Clamp01(have / (float)Mathf.Max(1, cap)) * Cells;
        if (shownHealth < 0f) { shownHealth = healthPart; shownCells = cellPart; }
        shownHealth = Mathf.MoveTowards(shownHealth, healthPart, Time.unscaledDeltaTime * 0.7f);
        shownCells = Mathf.MoveTowards(shownCells, cellPart, Time.unscaledDeltaTime * 3.5f);

        Cut(health, healthFill, shownHealth <= 0f ? 0f : HealthLeft + HealthLength * shownHealth, shownHealth > 0f);
        float whole = Mathf.Floor(shownCells), partial = shownCells - whole;
        float edge = TokenLeft + whole * TokenStep + (partial > 0f ? partial * (TokenStep + TokenEnd) : TokenEnd);
        Cut(tokens, tokenFill, edge, shownCells > 0f);

        bool danger = healthPart < 0.3f;
        low.enabled = danger;
        var red = danger ? Color.Lerp(Color.white, new Color(1f, 0.35f, 0.3f), 0.5f + 0.5f * Mathf.Sin(now * 8f)) : Color.white;
        healthText.Set(Mathf.RoundToInt(shownHealth * hpMax) + "/" + hpMax, red);
        tokenText.Set(have + "/" + cap, Color.white);
        float pop = (now - popAt) / 0.35f;
        tokenText.Root.localScale = Vector3.one * (pop < 1f ? 1f + 0.35f * Mathf.Sin(Mathf.PI * pop) : 1f);
        if (lastGold != int.MinValue && gold != lastGold) goldAt = now;
        lastGold = gold;
        float gp = (now - goldAt) / 0.35f;
        goldText.Root.localScale = Vector3.one * (gp < 1f ? 1f + 0.3f * Mathf.Sin(Mathf.PI * gp) : 1f);
        goldText.Set(Mathf.Abs(gold).ToString(), gold < 0 ? new Color(1f, 0.35f, 0.3f) : Color.white);
    }

    private void LateUpdate()
    {
        if (cam == null) return;
        float now = Time.unscaledTime;
        float halfHeight = -cam.transform.position.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * cam.aspect;
        float height = width * board.height / board.width;

        float hurt = (now - hurtAt) / 0.4f;
        float shake = hurt < 1f ? Mathf.Sin(hurt * 40f) * 0.07f * (1f - hurt) : 0f;
        float heal = (now - healAt) / 0.5f;
        float swell = heal < 1f ? 1f + 0.06f * Mathf.Sin(Mathf.PI * heal) : 1f;
        float no = (now - denyAt) / 0.3f;
        float refuse = no < 1f ? Mathf.Sin(no * Mathf.PI * 6f) * 0.06f * (1f - no) : 0f;

        transform.position = new Vector3(-halfWidth + cornerOffset.x + width * 0.5f + shake + refuse,
                                         halfHeight - cornerOffset.y - height * 0.5f, 0f);
        transform.localScale = Vector3.one * swell;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.1f) * 0.5f);

        skip.enabled = lit;
        if (lit)
        {
            float glow = 1.1f + 0.25f * Mathf.Sin(now * 7f);
            skip.color = new Color(glow, glow, glow, 1f);
        }
        tokens.transform.localPosition = new Vector3(lit ? Mathf.Sin(now * 23f) * 0.008f : 0f, 0f, -0.001f);
    }

    private Vector3 Local(float x, float z) => new Vector3(x * unit, (z - FrameLift) * unit, 0f);

    private SpriteRenderer Layer(string name, Texture2D texture, int order)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width / width);
        r.sortingOrder = order;
        return r;
    }

    private void Cut(SpriteRenderer target, Texture2D texture, float boardX, bool visible)
    {
        target.enabled = visible;
        if (!visible) return;
        int pixels = Mathf.Clamp(Mathf.RoundToInt(texture.width * 0.5f + boardX * unit * pixelsPerUnit), 4, texture.width);
        pixels = Mathf.Min(texture.width, (pixels + 3) / 4 * 4);
        long key = ((long)texture.GetInstanceID() << 20) ^ pixels;
        if (!cuts.TryGetValue(key, out var sprite))
        {
            sprite = Sprite.Create(texture, new Rect(0, 0, pixels, texture.height),
                                   new Vector2(texture.width * 0.5f / pixels, 0.5f), texture.width / width, 0, SpriteMeshType.FullRect);
            cuts[key] = sprite;
        }
        target.sprite = sprite;
    }

    private ToyNumber Number(string name, float x, float z, float height, float maxWidth)
    {
        var n = new ToyNumber(name, inkDigits, transform, height * unit, maxWidth * unit, -30);
        n.Root.localPosition = Local(x, z) + new Vector3(0f, 0f, -0.01f);
        return n;
    }
}
