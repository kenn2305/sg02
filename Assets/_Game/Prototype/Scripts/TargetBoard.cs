using System.Collections;
using UnityEngine;

// The bowl shaped toy board at the top of the screen. It shows the symbol to roll
// in a little drum, the level number and which box is selected, and it zooms in
// to reveal the next target when a level is cleared.
public class TargetBoard : MonoBehaviour
{
    [Tooltip("Sheet with the glyphs 0123456789/ in equal cells")]
    [SerializeField] Texture2D digits;

    [Header("Layout (board space)")]
    [SerializeField] Vector3 drumPosition = new Vector3(0f, -0.14f, 0.68f);
    [SerializeField] float drumScale = 0.55f;
    [SerializeField] Vector3 levelPosition = new Vector3(-1.45f, 0.05f, -0.09f);
    [SerializeField] Vector3 boxPosition = new Vector3(1.45f, 0.05f, -0.09f);
    [SerializeField] float digitHeight = 0.46f;
    [SerializeField] float numberWidth = 1.3f;

    [Header("Zoom")]
    [SerializeField] Vector3 zoomPosition = new Vector3(0f, 0.1f, -6.8f);
    [SerializeField] float zoomDuration = 0.75f;
    [Tooltip("How black everything behind the board gets while zoomed in")]
    [SerializeField, Range(0f, 1f)] float blackout = 1f;
    [SerializeField] float spinSpeed = 14f;
    [SerializeField] float landDuration = 2f;

    Camera cam;
    Quaternion drumRot;
    Color background;
    ReelView drum;
    ToyNumber level, box;
    float levelPunchAt = -10f, hintUntil = -10f;
    long hintBox;
    string levelText;
    SpriteRenderer dim;
    Vector3 homePosition, homeScale;
    float zoom;
    double offset;
    bool spinning, freeSpin;
    float landedAt = -10f;

    public Texture2D DigitSheet => digits;

    // how black the sheet in front of the scene is, 0..1 (screen text fades out with it)
    public float Darkness => blackout * Mathf.SmoothStep(0f, 1f, zoom * 1.5f);

    // centre of the target window in the world
    public Vector3 WindowPosition => transform.TransformPoint(new Vector3(0f, drumPosition.y, -0.3f));

    public void Init(GameObject reelPrefab, Camera camera, Quaternion baseRot, Color bg)
    {
        cam = camera;
        drumRot = baseRot;
        background = bg;
        homePosition = transform.position;
        homeScale = transform.localScale;

        // a small copy of the real reel, with only its drum left visible
        var slot = new GameObject("TargetDrum").transform;
        slot.SetParent(transform, false);
        slot.localPosition = drumPosition;
        drum = new ReelView(reelPrefab, slot, cam, baseRot);
        var drumRoot = FindDeep(drum.root, "Drum");
        foreach (var r in drum.root.GetComponentsInChildren<Renderer>(true))
            if (!r.transform.IsChildOf(drumRoot)) r.enabled = false;

        level = new ToyNumber("LevelNumber", digits, transform, digitHeight, numberWidth);
        level.root.localPosition = levelPosition;
        box = new ToyNumber("BoxNumber", digits, transform, digitHeight, numberWidth);
        box.root.localPosition = boxPosition;

        var white = Texture2D.whiteTexture;
        dim = new GameObject("TargetDim").AddComponent<SpriteRenderer>();
        dim.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        dim.transform.position = new Vector3(0f, 0f, -4f);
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

    // flashes, in red, the box that has to be solved first
    public void ShowHint(long boxNumber)
    {
        hintBox = boxNumber;
        hintUntil = Time.time + 1.2f;
    }

    // ignored while the drum is spinning to a new target
    public void SetTarget(int symbol)
    {
        if (!spinning) offset = symbol;
    }

    public void StartSpin()
    {
        spinning = true;
        freeSpin = true;
    }

    public void CancelSpin() => spinning = freeSpin = false;

    // slow down and stop exactly on the symbol
    public IEnumerator SpinTo(int symbol)
    {
        spinning = true;
        freeSpin = false;
        double from = offset;
        long start = (long)System.Math.Floor(offset);
        // enough extra turns that the cubic ease starts at about the free spin speed
        long to = start + 16 + ReelState.Mod(symbol - start, 8);
        for (float t = 0f; t < 1f; t += Time.deltaTime / landDuration)
        {
            offset = from + (to - from) * (1 - System.Math.Pow(1 - t, 3));
            yield return null;
        }
        offset = symbol;
        spinning = false;
        landedAt = Time.time;
    }

    public IEnumerator ZoomIn() => Zoom(1f);
    public IEnumerator ZoomOut() => Zoom(0f);

    IEnumerator Zoom(float goal)
    {
        float from = zoom;
        for (float t = 0f; t < 1f; t += Time.deltaTime / zoomDuration)
        {
            zoom = Mathf.Lerp(from, goal, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        zoom = goal;
    }

    void LateUpdate()
    {
        if (drum == null) return;
        float now = Time.time;
        if (freeSpin) offset += spinSpeed * Time.deltaTime;

        // narrow screens get a smaller close-up
        float halfWidth = (zoomPosition.z - cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float zoomScale = Mathf.Min(1f, halfWidth / 3f);

        float arc = Mathf.Sin(Mathf.PI * zoom);
        if (zoom > 0f)
        {
            // Travel in the close-up plane. The home pose is first projected onto that
            // plane (it looks identical), so the board never dips behind the black sheet.
            Vector3 eye = cam.transform.position;
            float k = (zoomPosition.z - eye.z) / (homePosition.z - eye.z);
            Vector3 start = eye + (homePosition - eye) * k;
            transform.position = Vector3.Lerp(start, zoomPosition, zoom) + new Vector3(0f, 0.2f * arc, 0f);
            transform.localScale = Vector3.Lerp(homeScale * k, Vector3.one * zoomScale, zoom);
        }
        else
        {
            transform.position = homePosition;
            transform.localScale = homeScale;
        }
        // it hangs on its beads, so it keeps swaying a little
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.3f) * 0.7f * (1f - zoom) + 6f * arc);

        float l = (now - landedAt) / 0.7f;
        float pop = l < 1f ? Mathf.Sin(l * Mathf.PI * 3f) * (1f - l) : 0f;
        var pose = ReelPose.Rest;
        float glow = 1.35f + (l < 1f ? 1.2f * (1f - l) : 0f);
        pose.tint = new Color(glow, glow, glow * 0.9f);
        pose.tintAmount = 1f;
        drum.Show(offset, 0, Vector3.zero, 0f, drumScale * (1f + 0.12f * pop), 1f, 1f, drumRot, background, pose);

        dim.enabled = zoom > 0.001f;
        // fully black well before the close-up ends, and back again on the way out
        dim.color = new Color(0f, 0f, 0f, Darkness);

        float t = (now - levelPunchAt) / 0.8f;
        level.root.localScale = Vector3.one * (t < 1f ? 1f + 0.55f * Mathf.Sin(Mathf.PI * t) * (1f - t * 0.5f) : 1f);
        box.root.localScale = Vector3.one * (now < hintUntil ? 1.2f + 0.15f * Mathf.Sin(now * 18f) : 1f);
    }

    static Transform FindDeep(Transform t, string name)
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
