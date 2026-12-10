using UnityEngine;

// How many boxes of each sort are left, in chalk at the right edge. World sprites, not OnGUI text,
// so that cards and their speech boxes pass over it.
public class BoxCounts
{
    private const float Depth = 1.4f;       // behind the card rack
    private const int Order = -60;

    private readonly Camera cam;
    private readonly Transform root;
    private readonly ToyText[] lines = new ToyText[5];

    public BoxCounts(Camera camera)
    {
        cam = camera;
        root = new GameObject("BoxCounts").transform;
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = new ToyText("Count" + i, root, 33f, 330f, Order);
            lines[i].Root.localPosition = new Vector3(0f, -42f * i, 0f);       // pixels of a 1920x1080 screen
        }
    }

    // text null hides them
    public void Show(string[] text, float light)
    {
        root.gameObject.SetActive(text != null);
        if (text == null) return;
        float dist = Depth - cam.transform.position.z;
        root.position = cam.ViewportToWorldPoint(new Vector3(0.9f, 0.73f, dist));
        root.localScale = Vector3.one * (2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080f);
        var tint = new Color(0.9f * light, 0.85f * light, 0.7f * light);
        for (int i = 0; i < lines.Length && i < text.Length; i++) lines[i].Set(text[i], tint);
    }
}
