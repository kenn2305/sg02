using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The toy keypad that pops up to jump to a box. Type a number (mouse or keyboard)
// and press GO, or press SOLVED to go to the latest finished box.
[RequireComponent(typeof(BoxCollider))]
public class JumpPad : MonoBehaviour
{
    [Header("Key labels")]
    [SerializeField] Texture2D goLabel;
    [SerializeField] Texture2D deleteLabel;
    [SerializeField] Texture2D solvedLabel;
    [SerializeField] Texture2D closeLabel;

    [Header("Layout")]
    [SerializeField] Vector3 openPosition = new Vector3(0f, -0.05f, -4f);
    [SerializeField] float openDuration = 0.28f;
    [SerializeField, Range(0f, 1f)] float blackout = 0.85f;

    class PadKey
    {
        public Transform root, visual;
        public Action press;
        public float hover, pressAt = -10f;
    }

    static readonly Color Red = new Color(0.62f, 0.09f, 0.06f), Blue = new Color(0.08f, 0.27f, 0.62f),
                          Green = new Color(0.1f, 0.42f, 0.11f), Yellow = new Color(0.72f, 0.47f, 0.04f),
                          Cream = new Color(0.85f, 0.79f, 0.62f);

    readonly List<PadKey> keys = new List<PadKey>();
    readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
    Camera cam;
    Material source;
    Texture2D digits;
    ToyNumber display;
    SpriteRenderer dim;
    Func<long, bool> jump;
    string typed = "";
    long count, lastSolved;
    float openedAt, denyAt = -10f;

    public bool IsOpen => gameObject.activeSelf;

    // jumpTo gets a box number starting at 1
    public void Init(Camera camera, Texture2D digitSheet, Func<long, bool> jumpTo)
    {
        cam = camera;
        digits = digitSheet;
        jump = jumpTo;
        source = GetComponentInChildren<Renderer>(true).sharedMaterial;

        display = new ToyNumber("Typed", digits, transform, 0.44f, 2.2f);
        display.root.localPosition = new Vector3(0f, 1.27f, -0.1f);

        Color[] cycle = { Red, Blue, Green, Yellow };
        for (int n = 1; n <= 9; n++)
        {
            int digit = n;
            var key = NewKey(new Vector2(((n - 1) % 3 - 1) * 0.9f, 0.42f - (n - 1) / 3 * 0.6f), new Vector2(0.72f, 0.5f), cycle[(n - 1) % 4], () => Type(digit));
            Digit(key, digit);
        }
        Label(NewKey(new Vector2(-0.9f, -1.38f), new Vector2(0.72f, 0.5f), Red, Erase), deleteLabel, 0.3f);
        Digit(NewKey(new Vector2(0f, -1.38f), new Vector2(0.72f, 0.5f), Blue, () => Type(0)), 0);
        Label(NewKey(new Vector2(0.9f, -1.38f), new Vector2(0.72f, 0.5f), Green, Go), goLabel, 0.36f);
        Label(NewKey(new Vector2(0f, -1.99f), new Vector2(2.52f, 0.48f), Yellow, Solved), solvedLabel, 0.36f);
        Label(NewKey(new Vector2(1.74f, 2.3f), new Vector2(0.5f, 0.5f), Red, Close), closeLabel, 0.36f);

        var white = Texture2D.whiteTexture;
        dim = new GameObject("JumpPadDim").AddComponent<SpriteRenderer>();
        dim.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        dim.transform.position = new Vector3(0f, 0f, openPosition.z + 1f);
        dim.transform.localScale = new Vector3(60f, 40f, 1f);

        Close();
    }

    // boxes: how many boxes the level has. solved: index of the latest finished box, -1 if none
    public void Open(long boxes, long solved)
    {
        count = boxes;
        lastSolved = solved;
        typed = "";
        openedAt = Time.unscaledTime;
        gameObject.SetActive(true);
        dim.enabled = true;
        Animate();
    }

    public void Close()
    {
        gameObject.SetActive(false);
        if (dim != null) dim.enabled = false;
    }

    // a click while open: press a key, or close when it lands outside the board
    public void Click(Vector2 screen)
    {
        if (!Physics.Raycast(cam.ScreenPointToRay(screen), out var hit) || !hit.transform.IsChildOf(transform))
        {
            Close();
            return;
        }
        var key = keys.Find(k => k.root == hit.transform);
        if (key == null) return;
        key.pressAt = Time.unscaledTime;
        key.press();
    }

    void Type(int digit)
    {
        if (typed.Length == 0 && digit == 0) return;
        if (typed.Length >= count.ToString().Length) { denyAt = Time.unscaledTime; return; }
        typed += digit;
    }

    void Erase()
    {
        if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
    }

    void Go()
    {
        if (long.TryParse(typed, out long box) && box >= 1 && box <= count && jump(box)) Close();
        else denyAt = Time.unscaledTime;
    }

    void Solved()
    {
        if (lastSolved >= 0 && jump(lastSolved + 1)) Close();
        else denyAt = Time.unscaledTime;
    }

    void Update()
    {
        ReadKeyboard();
        if (IsOpen) Animate();
    }

    void ReadKeyboard()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        for (int d = 0; d <= 9; d++)
        {
            var top = d == 0 ? Key.Digit0 : Key.Digit1 + (d - 1);
            if (keyboard[top].wasPressedThisFrame || keyboard[Key.Numpad0 + d].wasPressedThisFrame) Type(d);
        }
        if (keyboard.backspaceKey.wasPressedThisFrame) Erase();
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) Go();
        else if (keyboard.escapeKey.wasPressedThisFrame) Close();
    }

    void Animate()
    {
        float now = Time.unscaledTime;
        float t = Mathf.Clamp01((now - openedAt) / openDuration);
        float ease = 1f - Mathf.Pow(1f - t, 3f);

        // narrow screens get a smaller board
        float halfWidth = (openPosition.z - cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float fit = Mathf.Min(1f, halfWidth / 2.2f);
        transform.position = openPosition + new Vector3(0f, (1f - ease) * 1.2f, 0f);
        transform.localScale = Vector3.one * (fit * Mathf.Lerp(0.8f, 1f, ease));
        dim.color = new Color(0f, 0f, 0f, blackout * ease);

        // the typed number shakes red when it cannot be used
        float d = (now - denyAt) / 0.35f;
        bool denied = d < 1f;
        bool tooBig = long.TryParse(typed, out long value) && value > count;
        display.root.localPosition = new Vector3(denied ? Mathf.Sin(d * Mathf.PI * 7f) * 0.12f * (1f - d) : 0f, 1.27f, -0.1f);
        display.Set(typed, denied || tooBig ? new Color(1f, 0.35f, 0.3f) : Color.white);

        PadKey under = null;
        var pointer = Pointer.current;
        if (pointer != null && (!(pointer is Touchscreen) || pointer.press.isPressed)
            && Physics.Raycast(cam.ScreenPointToRay(pointer.position.ReadValue()), out var hit))
            under = keys.Find(k => k.root == hit.transform);

        foreach (var key in keys)
        {
            key.hover = Mathf.MoveTowards(key.hover, key == under ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            float p = (now - key.pressAt) / 0.2f;
            float push = p < 1f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(p)) : 0f;
            key.visual.localScale = Vector3.one * (1f + 0.1f * key.hover - 0.14f * push);
            key.visual.localPosition = new Vector3(0f, 0f, -0.1f * key.hover + 0.12f * push);
        }
    }

    PadKey NewKey(Vector2 position, Vector2 size, Color color, Action press)
    {
        var key = new PadKey { root = new GameObject("Key").transform, press = press };
        key.root.SetParent(transform, false);
        key.root.localPosition = new Vector3(position.x, position.y, -0.18f);
        key.root.gameObject.AddComponent<BoxCollider>().size = new Vector3(size.x, size.y, 0.25f);
        key.visual = new GameObject("Visual").transform;
        key.visual.SetParent(key.root, false);
        Block(key.visual, new Vector3(size.x, size.y, 0.16f), 0f, Cream);
        Block(key.visual, new Vector3(size.x - 0.09f, size.y - 0.09f, 0.18f), -0.02f, color);
        keys.Add(key);
        return key;
    }

    void Block(Transform parent, Vector3 size, float z, Color color)
    {
        if (!materials.TryGetValue(color, out var material))
        {
            material = new Material(source) { name = "JumpKey" };
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetTexture("_EmissionMap", Texture2D.whiteTexture);
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", color * 0.35f);
            materials[color] = material;
        }
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var collider = cube.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        cube.GetComponent<Renderer>().sharedMaterial = material;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = new Vector3(0f, 0f, z);
        cube.transform.localScale = size;
    }

    void Digit(PadKey key, int digit)
    {
        var number = new ToyNumber("Digit", digits, key.visual, 0.4f, 0.6f);
        number.root.localPosition = new Vector3(0f, 0f, -0.13f);
        number.Set(digit.ToString(), Color.white);
    }

    static void Label(PadKey key, Texture2D texture, float height)
    {
        var label = new GameObject("Label").AddComponent<SpriteRenderer>();
        label.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.height / height);
        label.transform.SetParent(key.visual, false);
        label.transform.localPosition = new Vector3(0f, 0f, -0.13f);
    }
}
