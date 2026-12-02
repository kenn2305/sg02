using UnityEngine;

// A toy sign that works as a button. The collider stays on this object and only
// the visual child moves, so hovering never flickers at the edges.
[RequireComponent(typeof(BoxCollider))]
public class SignButton : MonoBehaviour
{
    public enum Action { Prev, Stop, Reroll, Next, Jump }

    [SerializeField] Action action;
    [Tooltip("Child that holds the meshes")]
    [SerializeField] Transform visual;

    [Header("Idle")]
    [Tooltip("Brightness of a usable sign; above 1 lifts it out of the dark scene")]
    [SerializeField] float idleBrightness = 1.35f;

    [Header("Hover")]
    [SerializeField] float hoverScale = 1.1f;
    [SerializeField] float hoverLift = 0.35f;
    [SerializeField] float hoverTilt = 2.2f;
    [SerializeField] float hoverBrightness = 1.35f;

    [Header("Press")]
    [SerializeField] float pressScale = 0.86f;
    [SerializeField] float pressDepth = 0.45f;
    [SerializeField] float pressDuration = 0.25f;

    [Header("Disabled")]
    [Tooltip("A locked sign still reacts to the pointer, it is only a bit duller")]
    [SerializeField] float disabledBrightness = 0.8f;

    [Header("Glow")]
    [Tooltip("Self light so the letters read in the dark scene (needs Emission on the sign materials)")]
    [SerializeField] float glow = 0.22f;

    public Action Kind => action;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    Vector3 basePos, baseScale;
    Quaternion baseRot;
    Renderer[] renderers;
    MaterialPropertyBlock block;
    bool usable, hovered;
    float hover, lit, pressAt = -10f, denyAt = -10f;

    void Awake()
    {
        basePos = visual.localPosition;
        baseScale = visual.localScale;
        baseRot = visual.localRotation;
        renderers = visual.GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
    }

    public void SetUsable(bool value) => usable = value;
    public void SetHovered(bool value) => hovered = value;
    public void Press() => pressAt = Time.unscaledTime;
    // pressing a locked sign: it still goes down, then shakes its head
    public void Deny()
    {
        Press();
        denyAt = Time.unscaledTime;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        hover = Mathf.MoveTowards(hover, hovered ? 1f : 0f, dt * 8f);
        lit = Mathf.MoveTowards(lit, usable ? 1f : 0f, dt * 6f);
        float h = Mathf.SmoothStep(0f, 1f, hover);

        float p = (now - pressAt) / pressDuration;
        float push = p < 1f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(p)) : 0f;

        float d = (now - denyAt) / 0.3f;
        float shake = d < 1f ? Mathf.Sin(d * Mathf.PI * 6f) * 0.1f * (1f - d) : 0f;

        // negative z is toward the camera
        visual.localPosition = basePos + new Vector3(shake, 0f, -hoverLift * h + pressDepth * push);
        visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 9f) * hoverTilt * h) * baseRot;
        visual.localScale = baseScale * (Mathf.Lerp(1f, hoverScale, h) * Mathf.Lerp(1f, pressScale, push));

        // a press stays bright even if the action disables the button right away
        float b = Mathf.Lerp(disabledBrightness, idleBrightness, Mathf.Max(lit, push));
        b *= Mathf.Lerp(1f, hoverBrightness, h) + 0.5f * push;
        block.SetColor(BaseColor, new Color(b, b, b, 1f));
        float e = glow * Mathf.Lerp(0.65f, 1f, lit) * (1f + 0.8f * h + push);
        block.SetColor(EmissionColor, new Color(e, e, e, 1f));
        foreach (var r in renderers) r.SetPropertyBlock(block);
    }
}
