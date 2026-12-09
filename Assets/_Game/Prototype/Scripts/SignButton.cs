using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SignButton : MonoBehaviour
{
    public enum Action { Prev, Stop, Reroll, Next, Jump }

    [SerializeField] private Action action;
    [Tooltip("Child that holds the meshes")]
    [SerializeField] private Transform visual;

    [Header("Idle")]
    [Tooltip("Brightness of a usable sign; above 1 lifts it out of the dark scene")]
    [SerializeField] private float idleBrightness = 1.35f;

    [Header("Hover")]
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float hoverLift = 0.35f;
    [SerializeField] private float hoverTilt = 2.2f;
    [SerializeField] private float hoverBrightness = 1.35f;

    [Header("Press")]
    [SerializeField] private float pressScale = 0.86f;
    [SerializeField] private float pressDepth = 0.45f;
    [SerializeField] private float pressDuration = 0.25f;

    [Header("Flip (a two-faced sign, e.g. STOP / REROLL)")]
    [Tooltip("The sign shows a second face and acts as this action while flipped")]
    [SerializeField] private bool canFlip;
    [SerializeField] private Action flipAction = Action.Reroll;
    [SerializeField] private float flipStiffness = 190f;
    [SerializeField] private float flipDamping = 13f;
    [Tooltip("How far the sign hops toward the camera while it turns")]
    [SerializeField] private float flipHop = 0.7f;

    [Header("Disabled")]
    [Tooltip("A locked sign still reacts to the pointer, it is only a bit duller")]
    [SerializeField] private float disabledBrightness = 0.8f;

    [Header("Glow")]
    [Tooltip("Self light so the letters read in the dark scene (needs Emission on the sign materials)")]
    [SerializeField] private float glow = 0.22f;

    public Action Kind => canFlip && flipped ? flipAction : action;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    private Vector3 basePos, baseScale;
    private Quaternion baseRot;
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private bool usable, hovered, flipped;
    private float flipAngle, flipSpeed;
    private float hover, lit, pressAt = -10f, denyAt = -10f;

    private void Awake()
    {
        basePos = visual.localPosition;
        baseScale = visual.localScale;
        baseRot = visual.localRotation;
        renderers = visual.GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
    }

    public void SetUsable(bool value) => usable = value;
    public void SetHovered(bool value) => hovered = value;
    public void SetFlipped(bool value) => flipped = canFlip && value;
    public void Press() => pressAt = Time.unscaledTime;
    public void Deny()
    {
        Press();
        denyAt = Time.unscaledTime;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        hover = Mathf.MoveTowards(hover, hovered ? 1f : 0f, dt * 8f);
        lit = Mathf.MoveTowards(lit, usable ? 1f : 0f, dt * 6f);
        float h = Mathf.SmoothStep(0f, 1f, hover);

        float p = (now - pressAt) / pressDuration;
        float push = p < 1f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(p)) : 0f;

        float d = (now - denyAt) / 0.3f;
        float shake = d < 1f ? Mathf.Sin(d * Mathf.PI * 6f) * 0.1f * (1f - d) : 0f;

        // flip: a springy turn about the sign's horizontal axis that overshoots and settles, with a hop toward the camera
        float step = Mathf.Min(dt, 1f / 30f);
        flipSpeed += (flipStiffness * ((flipped ? 180f : 0f) - flipAngle) - flipDamping * flipSpeed) * step;
        flipAngle += flipSpeed * step;
        float turn = Mathf.Sin(Mathf.Clamp01(flipAngle / 180f) * Mathf.PI);

        visual.localPosition = basePos + new Vector3(shake, 0f, -hoverLift * h + pressDepth * push - flipHop * turn);
        visual.localRotation = Quaternion.Euler(flipAngle, 0f, 0f) * Quaternion.Euler(0f, 0f, Mathf.Sin(now * 9f) * hoverTilt * h) * baseRot;
        visual.localScale = baseScale * (Mathf.Lerp(1f, hoverScale, h) * Mathf.Lerp(1f, pressScale, push) * (1f + 0.1f * turn));

        float b = Mathf.Lerp(disabledBrightness, idleBrightness, Mathf.Max(lit, push));
        b *= Mathf.Lerp(1f, hoverBrightness, h) + 0.5f * push;
        block.SetColor(BaseColor, new Color(b, b, b, 1f));
        float e = glow * Mathf.Lerp(0.65f, 1f, lit) * (1f + 0.8f * h + push);
        block.SetColor(EmissionColor, new Color(e, e, e, 1f));
        foreach (var r in renderers) r.SetPropertyBlock(block);
    }
}
