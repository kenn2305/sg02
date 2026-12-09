using UnityEngine;

public class CarouselLayout
{
    public CarouselLayout(float spacing, float sideDepth, float sideYaw, int sideCount, float sideScale,
                          float farBrightness, Color background, Quaternion baseRotation, float numberDrop, float labelRise)
    {
        Spacing = spacing;
        SideDepth = sideDepth;
        SideYaw = sideYaw;
        SideCount = sideCount;
        SideScale = sideScale;
        FarBrightness = farBrightness;
        Background = background;
        BaseRotation = baseRotation;
        NumberDrop = numberDrop;
        LabelRise = labelRise;
    }

    public float Spacing { get; }
    public float SideDepth { get; }
    public float SideYaw { get; }
    public int SideCount { get; }
    public float SideScale { get; }
    public float FarBrightness { get; }
    public Color Background { get; }
    public Quaternion BaseRotation { get; }
    public float NumberDrop { get; }
    public float LabelRise { get; }
}

public class CarouselView
{
    private readonly CarouselLayout layout;
    private readonly Transform root;
    private readonly LevelBoxes boxes;
    private readonly CarouselCursor cursor;
    private readonly BoxModels models;
    private readonly BoxArrivals arrivals;
    private readonly DisplayStats stats;
    private readonly ScreenText text;
    private readonly ToyNumber[] numbers;

    public CarouselView(CarouselLayout layout, Transform root, LevelBoxes boxes, CarouselCursor cursor, BoxModels models,
                        BoxArrivals arrivals, DisplayStats stats, ScreenText text, Texture2D digits, float numberSize)
    {
        this.layout = layout;
        this.root = root;
        this.boxes = boxes;
        this.cursor = cursor;
        this.models = models;
        this.arrivals = arrivals;
        this.stats = stats;
        this.text = text;
        numbers = new ToyNumber[(layout.SideCount + 1) * 2 + 1];
        for (int k = 0; k < numbers.Length; k++) numbers[k] = new ToyNumber("BoxLabel", digits, root, numberSize, 2.2f, -50);
        models.CreateSlots(numbers.Length);
    }

    public void Hide()
    {
        models.HideAll();
        foreach (var number in numbers) number.Root.gameObject.SetActive(false);
    }

    public void Draw(float dt, bool changingLevel)
    {
        float whole = Mathf.Floor(cursor.Offset);
        long middle = cursor.View + (long)whole;
        float fraction = cursor.Offset - whole;

        int half = (numbers.Length - 1) / 2;
        for (int k = -half; k <= half; k++)
        {
            long box = middle + k;
            float x = k - fraction;
            if (box < 0 || box >= boxes.Count || Mathf.Abs(x) >= layout.SideCount + 1f)
            {
                models.Hide(k + half);
                numbers[k + half].Root.gameObject.SetActive(false);
                continue;
            }
            DrawBox(k + half, box, x, dt, changingLevel);
        }
    }

    private void DrawBox(int slot, long box, float x, float dt, bool changingLevel)
    {
        float d = Mathf.Abs(x);
        float near = layout.SideCount > 0 ? Mathf.Clamp01(d / layout.SideCount) : 1f;
        float bright = Mathf.Lerp(1f, layout.FarBrightness, Mathf.SmoothStep(0, 1, near));
        float alpha = 1f - Mathf.SmoothStep(0, 1, d - layout.SideCount);
        var position = new Vector3(x * layout.Spacing, 0, d * d * layout.SideDepth);
        float scale = Mathf.Lerp(1f, layout.SideScale, near);
        float yaw = x * layout.SideYaw;
        bool locked = box > boxes.Frontier;
        if (locked) bright *= 0.7f;

        var reel = boxes.Get(box);
        var kind = boxes.KindOf(box);
        reel.UseFaces(kind.Faces);
        var pose = ReelAnim.Evaluate(reel, Time.time);
        bool hopping = stats.BounceReel == box && reel.Mode == ReelMode.Spin && !changingLevel && !arrivals.Has(box);
        reel.Hop(hopping, dt);
        if (reel.BounceWeight > 0f) ReelAnim.Bounce(ref pose, Time.time + reel.Phase * 0.13f, reel.BounceWeight);
        ReelAnim.Slide(ref pose, Time.time - cursor.MovedAt, cursor.Direction, 1f - Mathf.Clamp01(d));

        int model = models.IdOf(box, boxes.Level, kind), under = -1;
        var underPose = pose;
        arrivals.Apply(box, root.TransformPoint(position + new Vector3(0f, 0.3f, -1.5f)), ref pose, ref model, ref under);
        models.Target = boxes.Target;
        models.Hide(slot, model, under);
        if (under >= 0) Show(models.View(slot, under), reel, position, yaw, scale, bright, alpha, underPose);
        Show(models.View(slot, model), reel, position, yaw, scale, bright, alpha, pose);
        DrawNumber(numbers[slot], box + 1, reel.Mode, locked, position, yaw, scale, bright, alpha, 1f - Mathf.Clamp01(d));

        if (kind.Title != null && d < 2f)
            text.Labels.Add(new BoxLabel(
                kind.Title,
                kind.TitleColor,
                root.TransformPoint(position + Quaternion.Euler(0, yaw, 0) * new Vector3(0f, layout.LabelRise, -1.2f) * scale),
                scale,
                alpha * (1f - Mathf.Clamp01(d - 1f))));
    }

    private void Show(ReelView view, ReelState reel, Vector3 position, float yaw, float scale, float bright, float alpha, ReelPose pose) =>
        view.Show(reel.Offset, reel.Phase, position, yaw, scale, bright, alpha, layout.BaseRotation, layout.Background, pose);

    private void DrawNumber(ToyNumber number, long value, ReelMode mode, bool locked, Vector3 position, float yaw, float scale,
                    float bright, float alpha, float centre)
    {
        number.Root.gameObject.SetActive(true);
        number.Root.localPosition = position + Quaternion.Euler(0, yaw, 0) * new Vector3(0f, -layout.NumberDrop, -1.45f) * scale;
        number.Root.localScale = Vector3.one * (scale * Mathf.Lerp(1f, 1.2f, centre));
        Color c = mode == ReelMode.Correct ? new Color(0.45f, 1f, 0.45f)
                : mode == ReelMode.Wrong ? new Color(1f, 0.4f, 0.35f)
                : locked ? new Color(0.5f, 0.5f, 0.55f)
                : Color.Lerp(Color.white, new Color(1f, 0.82f, 0.28f), centre);
        c = Color.Lerp(layout.Background, c, bright);
        c.a = alpha;
        number.Set(value.ToString(), c);
    }
}
