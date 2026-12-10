using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Cards in a line, or fanned along an arc, that squeeze together as there are more of them. They can be hovered, clicked and, when
// Moved is set, dragged to another place: the others slide to make room while the card is held, and nothing moves after the drop.
public class CardRow
{
    private const float DragStart = 12f, Slide = 14f, Grow = 10f, TiltX = 16f, TiltY = 22f;
    private const int TopLayer = 120;      // how far above the others a hovered or held card is drawn
    private const float FlyTime = 0.45f, Sway = 0.012f, MaxSway = 18f, Patience = 1.5f, BeatTime = 0.35f;

    private readonly Camera cam;
    private readonly int order;
    private readonly List<SpriteRenderer> cards = new List<SpriteRenderer>();
    private readonly List<float> shown = new List<float>();     // the place each card is drawn at, between places while it slides
    private readonly List<float> grown = new List<float>();     // 0 at rest, 1 fully hovered
    private readonly List<Vector2> lean = new List<Vector2>();  // where on a hovered card the pointer is, -0.5..0.5
    private int count, pressed = -1, target;
    private bool dragging, quiet;   // quiet: nothing is hovered after a drop until the pointer moves, so the cards stay put
    private Vector2 pressedAt, droppedAt;

    public Transform Root { get; }
    public Vector2 Arc;         // half axes of the ellipse the cards stand on, Root at its middle; zero for a straight line
    public float Height = 1f, Step = 1f, Span = 5f;     // Step and Span are lengths on a line, degrees on an arc
    public float HoverGrow = 1.1f;
    public float Lift;          // how far towards the camera a held card comes, so that it passes over everything
    public float HoverY = float.MinValue;      // a hovered card rises at least this high, clear of what is below
    public int Hovered { get; private set; } = -1;
    public Action<int> Clicked;
    public Action<int, int> Moved;
    public Func<int, Vector2, bool> Dropped;    // a card let go of somewhere: true when it was taken from there
    public int Front;           // the sorting order of a hovered, held or flying card; zero keeps it just above its row

    private int flying = -1, parked = -1;   // parked: a taken card waits where it was let go until the answer is in
    private Vector3 flyFrom, parkedAt;
    private float flySize, flyStart, parkedSize, parkedSince, sway;
    private Vector2 heldAt;
    private readonly Dictionary<int, float> beats = new Dictionary<int, float>();      // cards showing that they have acted, since when

    public bool Dragging => dragging;

    public CardRow(string name, Transform parent, Camera camera, int sortingOrder)
    {
        cam = camera;
        order = sortingOrder;
        Root = new GameObject(name).transform;
        Root.SetParent(parent, false);
    }

    private bool Curved => Arc != Vector2.zero;

    private float Spacing
    {
        get
        {
            if (count < 2) return 0f;
            var shape = CardCatalog.Picture(CardCatalog.Common[0]);
            float size = Curved || shape == null ? 0f : Height * shape.bounds.size.x / shape.bounds.size.y;
            // shortcut: one line only, names overlap past ~10 cards; add a second line if slots ever grow that far
            return Mathf.Min(Step, Mathf.Max(0f, Span - size) / (count - 1));
        }
    }

    private float Start => -Spacing * (count - 1) * 0.5f;

    public Transform Card(int index) => cards[index].transform;

    // the card comes to its place from somewhere else in the world, in a hop
    public void Fly(int index, Vector3 from, float size)
    {
        flying = index;
        flyFrom = Root.InverseTransformPoint(from);
        flySize = size;
        flyStart = Time.time;
    }

    public void Pulse(int index) => beats[index] = Time.time;

    public Vector3 Spot(float index)
    {
        float along = Start + index * Spacing;
        if (!Curved) return Vector3.right * along;
        float a = along * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a) * Arc.x, Mathf.Cos(a) * Arc.y, 0f);
    }

    // straight out of the ellipse at a place on it: the way a card there points
    private Vector3 Out(Vector3 spot) =>
        Curved ? new Vector3(spot.x / (Arc.x * Arc.x), spot.y / (Arc.y * Arc.y), 0f).normalized : Vector3.up;

    public void Show(IReadOnlyList<string> ids, bool interactive)
    {
        count = ids.Count;
        while (cards.Count < count) cards.Add(CardCatalog.Add("Card", Root));
        while (shown.Count < cards.Count) { shown.Add(shown.Count); grown.Add(0f); lean.Add(Vector2.zero); }
        for (int i = 0; i < cards.Count; i++)
        {
            bool used = i < count && !string.IsNullOrEmpty(ids[i]);
            cards[i].gameObject.SetActive(used);
            if (used) cards[i].sprite = CardCatalog.Picture(ids[i]);
        }

        if (parked >= 0 && (parked >= count || string.IsNullOrEmpty(ids[parked]))) parked = -1;
        if (parked >= 0 && Time.time - parkedSince > Patience)      // refused after all: back it goes
        {
            Fly(parked, Root.TransformPoint(parkedAt), parkedSize);
            parked = -1;
        }

        var pointer = Pointer.current;
        if (!interactive || pointer == null)
        {
            pressed = Hovered = -1;
            dragging = false;
        }
        else Read(pointer);

        for (int i = 0; i < count; i++)
        {
            bool held = dragging && i == pressed, up = held || (!dragging && i == Hovered);
            int place = i;
            if (dragging && !held)
            {
                if (i > pressed) place--;
                if (place >= target) place++;
            }
            shown[i] = dragging && !held ? Mathf.Lerp(shown[i], place, Mathf.Min(1f, Time.deltaTime * Slide)) : place;

            var t = cards[i].transform;
            float ease = Mathf.Min(1f, Time.deltaTime * Grow);
            grown[i] = Mathf.Lerp(grown[i], up ? 1f : 0f, ease);
            Vector2 aim = Vector2.zero;
            if (up && !held && pointer != null)
            {
                var p = (OnRow(pointer.position.ReadValue(), 0f) - t.localPosition) / (Height * HoverGrow);
                aim = new Vector2(Mathf.Clamp(p.x, -0.5f, 0.5f), Mathf.Clamp(p.y, -0.5f, 0.5f));
            }
            lean[i] = Vector2.Lerp(lean[i], aim, ease);
            float size = Height * Mathf.Lerp(1f, HoverGrow, grown[i]);
            if (held)
            {
                Vector2 at = pointer.position.ReadValue();
                var near = OnRow(at, Lift);
                size *= Vector3.Distance(cam.transform.position, Root.TransformPoint(near))
                    / Vector3.Distance(cam.transform.position, Root.TransformPoint(OnRow(at, 0f)));
                t.localPosition = near;
                // the card swings behind the hand that carries it, and settles when the hand stops
                float speed = (at.x - heldAt.x) / Mathf.Max(Time.deltaTime, 1e-4f) * 1080f / Screen.height;
                heldAt = at;
                sway = Mathf.Lerp(sway, Mathf.Clamp(-speed * Sway, -MaxSway, MaxSway), Mathf.Min(1f, Time.deltaTime * Grow));
                t.localRotation = Quaternion.Euler(0f, -sway, sway);
            }
            else
            {
                var spot = Spot(shown[i]);
                var outward = Out(spot);
                var raised = spot + outward * (Height * 0.08f);
                raised.y = Mathf.Max(raised.y, HoverY);
                raised.z = -0.05f;
                t.localPosition = Vector3.Lerp(spot, raised, grown[i]);
                // a hovered card stands up straight and leans away from the pointer
                float roll = -Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg * (1f - grown[i]);
                t.localRotation = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(lean[i].y * TiltX, -lean[i].x * TiltY, 0f);
                if (Lift > 0f && grown[i] > 0.01f)
                {
                    // towards the camera along its line of sight, so it passes in front of the boxes without moving on screen
                    var world = Root.TransformPoint(t.localPosition);
                    float far = Vector3.Distance(cam.transform.position, world), near = (far - Lift * grown[i]) / far;
                    t.localPosition = Root.InverseTransformPoint(Vector3.Lerp(cam.transform.position, world, near));
                    size *= near;
                }
            }

            float squash = 0f;
            if (i == parked && !held)
            {
                t.localPosition = parkedAt;
                size = parkedSize;
                up = true;
            }
            else if (i == flying && !held)
            {
                float u = (Time.time - flyStart) / FlyTime;
                if (u >= 1f) flying = -1;
                else
                {
                    float e = Mathf.SmoothStep(0f, 1f, u);
                    t.localPosition = Vector3.Lerp(flyFrom, t.localPosition, e) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * Height * 0.3f);
                    t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 8f) * t.localRotation;
                    size = Mathf.Lerp(flySize, size, e);
                    squash = u > 0.8f ? Mathf.Sin((u - 0.8f) * 5f * Mathf.PI) * 0.1f : 0f;    // lands with a squash
                    up = true;
                }
            }
            if (beats.TryGetValue(i, out float since))
            {
                float u = (Time.time - since) / BeatTime;
                if (u >= 1f) beats.Remove(i);
                else
                {
                    // one small hop
                    float air = Mathf.Sin(u * Mathf.PI);
                    t.localPosition += Vector3.up * (Height * 0.14f * air);
                    size *= 1f + 0.08f * air;
                    up = true;
                }
            }
            t.localScale = new Vector3(size * (1f + squash), size * (1f - squash), size);
            int top = Front != 0 ? Front : order + TopLayer;
            cards[i].sortingOrder = up ? top : order + place;      // the later card lies on top
        }
    }

    private void Read(Pointer pointer)
    {
        Vector2 at = pointer.position.ReadValue();
        if (quiet && (at - droppedAt).magnitude > DragStart) quiet = false;
        Hovered = quiet || pointer is Touchscreen && !pointer.press.isPressed ? -1 : Under(at);
        if (pointer.press.wasPressedThisFrame)
        {
            pressed = Under(at);
            pressedAt = heldAt = at;
            dragging = false;
            sway = 0f;
        }
        if (pressed < 0 || pressed >= count) return;
        // a release lost while the window was in the background must not leave a card stuck to the pointer
        if (!pointer.press.isPressed && !pointer.press.wasReleasedThisFrame) { pressed = -1; dragging = false; return; }
        if ((Moved != null || Dropped != null) && !dragging && (at - pressedAt).magnitude > DragStart)
        {
            dragging = true;
            target = pressed;
        }
        if (dragging && Moved != null) target = PlaceAt(at);
        if (!pointer.press.wasReleasedThisFrame) return;

        int from = pressed;
        pressed = -1;
        if (!dragging)
        {
            if (Under(at) == from) Clicked?.Invoke(from);
            return;
        }
        dragging = false;
        quiet = true;
        droppedAt = at;
        Hovered = -1;
        if (Moved == null)
        {
            var t = cards[from].transform;
            if (Dropped(from, at)) { parked = from; parkedAt = t.localPosition; parkedSize = t.localScale.x; parkedSince = Time.time; }
            else Fly(from, t.position, t.localScale.x);
            grown[from] = 0f;
            return;
        }
        // the cards change places now, so what each place had grown to would show on the wrong card
        for (int i = 0; i < grown.Count; i++) { grown[i] = 0f; lean[i] = Vector2.zero; }
        if (target == from) return;
        var card = cards[from];     // already in its new order this frame, before the new ids come in
        cards.RemoveAt(from);
        cards.Insert(target, card);
        Moved(from, target);
    }

    private int PlaceAt(Vector2 screen)
    {
        if (Spacing <= 0f) return pressed;
        var p = OnRow(screen, 0f);
        float along = Curved ? Mathf.Atan2(p.x / Arc.x, p.y / Arc.y) * Mathf.Rad2Deg : p.x;
        return Mathf.Clamp(Mathf.RoundToInt((along - Start) / Spacing), 0, count - 1);
    }

    private int Under(Vector2 screen)
    {
        // against where the cards rest, so a card that rises under the pointer does not flicker; the later card lies on top
        var at = OnRow(screen, 0f);
        for (int i = count - 1; i >= 0; i--)
        {
            if (!cards[i].gameObject.activeInHierarchy || cards[i].sprite == null) continue;
            var spot = Spot(i);
            var outward = Out(spot);
            var p = Quaternion.Euler(0f, 0f, Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg) * (at - spot) / Height;
            var b = cards[i].sprite.bounds;
            if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y) return i;
        }
        // the raised part of the hovered card keeps it
        return Hovered >= 0 && Hovered < count && Hit(cam, cards[Hovered], screen) ? Hovered : -1;
    }

    // tested in the sprite's own space, so a tilted card is hit where it is drawn
    public static bool Hit(Camera cam, SpriteRenderer r, Vector2 screen)
    {
        if (r.sprite == null || !r.gameObject.activeInHierarchy) return false;
        var ray = cam.ScreenPointToRay(screen);
        if (!new Plane(r.transform.forward, r.transform.position).Raycast(ray, out float d)) return false;
        var p = r.transform.InverseTransformPoint(ray.GetPoint(d));
        var b = r.sprite.bounds;
        return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
    }

    // the point of the row's plane, lifted towards the camera, under a screen position
    private Vector3 OnRow(Vector2 screen, float lift)
    {
        var ray = cam.ScreenPointToRay(screen);
        var plane = new Plane(Vector3.forward, Root.position + Vector3.back * lift);
        return plane.Raycast(ray, out float d) ? Root.InverseTransformPoint(ray.GetPoint(d)) : Vector3.zero;
    }
}
