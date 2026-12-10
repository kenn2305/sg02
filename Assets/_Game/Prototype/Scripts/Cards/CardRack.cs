using UnityEngine;

// The cards you hold, in a gentle fan above the row of sign buttons; drag one to another place.
public class CardRack
{
    private const float Depth = 0.8f;       // behind the sign buttons, which stand at 0, and in front of the boxes
    private const float Raise = 56f;        // clear of the bottom edge, in step with the sign buttons

    private readonly Camera cam;
    private readonly Transform root, plate;
    private readonly CardRow row;
    private readonly CardTip tip;
    private string[] held = new string[0];
    private readonly ToyText count, wish;
    private readonly Transform wishPlate;
    private static readonly string[] Faces = { "MONSTER", "BEAR", "RABBIT", "SUN", "SPIDER", "GHOST", "HEART", "SMILEY" };

    public CardRack(Camera camera, ILevelRequests requests)
    {
        cam = camera;
        // measured in pixels of a 1920x1080 screen, from the middle of its bottom edge
        root = new GameObject("CardRack").transform;
        // drawn over the boxes and their numbers; the rack is hidden whenever a board or the jump pad dims the screen
        plate = CardCatalog.Add("CountPlate", root, "ui_plate", 99).transform;
        plate.localScale = Vector3.one * 64f;
        count = new ToyText("RackCount", root, 28f, 200f, 101);
        wishPlate = CardCatalog.Add("WishPlate", root, "ui_plate", 99).transform;
        wishPlate.localScale = Vector3.one * 64f;
        wish = new ToyText("RackWish", root, 24f, 200f, 101);
        row = new CardRow("RackCards", root, camera, 120)
        {
            Arc = new Vector2(900f, 230f), Height = 240f, Step = 9f, Span = 56f, HoverGrow = 1.45f, HoverY = 300f, Lift = 3.5f,
            Front = 500         // a card in the hand's way is read over the boxes and their numbers
        };
        row.Moved = (from, to) => requests.MoveCard(from, to);
        tip = new CardTip("RackTip", camera);
    }

    public void Pulse(string card)
    {
        int i = System.Array.IndexOf(held, card);
        if (i >= 0) row.Pulse(i);
    }

    public void Show(RunState state, bool visible)
    {
        held = state.Cards;
        CardCatalog.Preload();
        root.gameObject.SetActive(visible);
        if (!visible) { tip.Show(null, null); return; }
        // pinned to the bottom, sized by the screen height
        float dist = Depth - cam.transform.position.z;
        float unit = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080f;
        var eye = cam.transform.position;
        root.position = new Vector3(eye.x, eye.y - unit * (540f - Raise), Depth);
        root.localScale = Vector3.one * unit;
        plate.localPosition = new Vector3(540f * cam.aspect - 130f, 125f, 0f);     // bottom right, clear of the LOG OUT button
        count.Root.localPosition = plate.localPosition + new Vector3(0f, 0f, -0.1f);
        count.Set($"CARDS {state.Cards.Length}/{state.CardSlots}", new Color(0.96f, 0.93f, 0.85f));
        // what Bloody Mary asks for, on a second plate above the count
        bool asks = state.Mary >= 0 && state.Mary < Faces.Length;
        wishPlate.gameObject.SetActive(asks);
        wish.Root.gameObject.SetActive(asks);
        wishPlate.localPosition = plate.localPosition + new Vector3(0f, 75f, 0f);
        wish.Root.localPosition = wishPlate.localPosition + new Vector3(0f, 0f, -0.1f);
        if (asks) wish.Set("MARY: " + Faces[state.Mary], new Color(1f, 0.45f, 0.4f));
        row.Show(state.Cards, true);
        int over = row.Dragging ? -1 : row.Hovered;
        tip.Show(over >= 0 && over < state.Cards.Length ? row.Card(over).GetComponent<SpriteRenderer>() : null,
                 over >= 0 && over < state.Cards.Length ? state.Cards[over] : null);
    }
}
