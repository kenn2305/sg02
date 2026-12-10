using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// The shop sign: it drops from above with a bounce, waits for SKIP, then slides back up.
public class ShopBoard
{
    // The board body (without ropes) is BodyWidth x BodyHeight model units, centred on the model origin; it fills Fill of the screen height
    private const float Depth = -7.3f, BodyHeight = 9.6f, BodyWidth = 17f, Fill = 0.9f, HangBelow = 5.0f;
    // Drop: free fall, two clear bounces, settle. Rise: a dip, then it shoots up.
    private const float FallTime = 0.5f, Bounce1 = 0.34f, Bounce2 = 0.2f, Bounce1Height = 0.11f, Bounce2Height = 0.035f;
    private const float RiseTime = 0.8f;
    private const float DealGap = 0.14f, DealTime = 0.35f;    // the cards on sale come out one after another
    private static readonly Vector3 PriceSpot = new Vector3(-0.65f, -0.5f, 0.6f);
    private const float CardsX = 1.7f, OfferY = 2.35f, PlateY = 0.5f, HandY = -2.4f;
    private static readonly Color Chalk = new Color(0.96f, 0.93f, 0.85f), Gold = new Color(1f, 0.82f, 0.28f), Broke = new Color(1f, 0.35f, 0.3f);
    private const float Damp = 4.5f, Gain = 0.04f, MaxOffset = 0.5f, Lift = 0.16f, HoverLift = 0.1f, PressDip = 0.1f;
    // Every piece of the sign is its own spring: slabs, beam, both ropes, header, card panel, frame. Index 0 = SKIP, 1 = REROLL, 2 = STATS.
    private static readonly string[] PartNames = { "Sign_SKIP", "Sign_REROLL_SHOP", "Sign_STATS", "Part_Beam", "Part_RopeL", "Part_RopeR", "Part_Header", "Part_Cards", "Part_Frame" };
    private static readonly float[] Stiff = { 55, 70, 60, 40, 35, 35, 55, 48, 80 };
    private static readonly float[] GainMul = { 1.8f, 1.35f, 1.7f, 0.5f, 1.6f, 1.6f, 1.1f, 1.4f, 0.7f };
    private static readonly float[] Kick = { 10, 7, 9, 2, 8, 8, 5, 6, 3 };      // how hard each piece is shaken when the board lands
    private static readonly float[] RollK = { 10, 10, 10, 0, -7, 7, 3, -4, 0 };     // roll per unit of offset: ropes sway about their top end

    private readonly Camera cam;
    private readonly Transform root;
    private readonly Transform skip;
    private readonly Collider skipHit, rerollHit;
    private readonly ToyNumber price;
    private readonly ToyText free;      // stands where the price does when the reroll costs nothing
    private readonly ToyText[] stats = new ToyText[3];
    private readonly Transform rerollPart, statsPart;
    private readonly Transform[] parts;
    private readonly Vector3[] homePos, pivot;
    private float hoverSkip, hoverReroll;
    private readonly Quaternion[] homeRot;
    private readonly Transform modelT;
    private readonly float[] off, vel;

    private readonly SpriteRenderer shadow;

    private readonly Transform face;
    private readonly CardRow offers, hand;
    private readonly CardTip tip;
    private string bought;          // on its way from the counter to the hand
    private Vector3 boughtFrom;
    private float boughtSize;
    private readonly List<SpriteRenderer> plates = new List<SpriteRenderer>();
    private readonly List<ToyText> prices = new List<ToyText>();
    private SpriteRenderer sellPlate;
    private ToyText sellText, handCount;
    private RunState state;
    private int selected = -1;
    private float refusedAt = -10f, dealAt;
    private string[] rerolled;      // the offers a bought reroll is about to replace
    public ILevelRequests Cards;

    private float scale = 1f, restY, topY, lastY, lastVel, clock, pressedAt = -10f, rerollAt = -10f, shuffleAt = -10f, denyAt = -10f, squash, landedAt = 99f;
    private bool pressed;

    public bool Waiting { get; private set; }
    public Action RerollRequested;

    public ShopBoard(GameObject prefab, Camera camera, Texture2D digits)
    {
        cam = camera;
        root = new GameObject("ShopBoard").transform;
        var model = UnityEngine.Object.Instantiate(prefab, root).transform;
        model.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

        modelT = model;
        skip = Find(model, "Sign_SKIP");
        skipHit = AddBox(skip);
        rerollPart = Find(model, "Sign_REROLL_SHOP");
        statsPart = Find(model, "Sign_STATS");
        rerollHit = AddBox(rerollPart);
        parts = new Transform[PartNames.Length];
        for (int i = 0; i < parts.Length; i++) parts[i] = Group(model, PartNames[i]);
        pivot = new Vector3[parts.Length];
        foreach (int i in new[] { 4, 5 })   // ropes swing from their top end
        {
            var rs = parts[i].GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            pivot[i] = parts[i].parent.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));   // in the parent's space
        }
        price = new ToyNumber("ShopPrice", digits, root, 0.62f, 1.3f, 200);
        free = new ToyText("ShopFree", root, 0.5f, 1.3f, 200);
        for (int i = 0; i < stats.Length; i++) stats[i] = new ToyText("ShopStat" + i, root, 0.38f, 2.7f, 200);
        homePos = new Vector3[parts.Length];
        homeRot = new Quaternion[parts.Length];
        off = new float[parts.Length];
        vel = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            homePos[i] = parts[i].localPosition;
            homeRot[i] = parts[i].localRotation;
            if (i != 4 && i != 5) pivot[i] = homePos[i];   // everything but the ropes turns about its own centre
        }
        shadow = MakeShadow();

        // the cards and their price tags ride on the card windows, in board units: x right, y up
        face = new GameObject("ShopFace").transform;
        face.SetParent(root, false);
        offers = new CardRow("Offers", face, camera, 210) { Height = 2.95f, Step = 3.4f, Span = 11f, HoverGrow = 1.06f, Front = 400 };
        offers.Root.localPosition = new Vector3(CardsX, OfferY, 0f);
        hand = new CardRow("Hand", face, camera, 210) { Height = 2.65f, Step = 2.45f, Span = 11f, HoverGrow = 1.06f, Front = 400 };
        hand.Root.localPosition = new Vector3(CardsX, HandY, 0f);
        hand.Clicked = i => selected = selected == i ? -1 : i;
        hand.Moved = (from, to) => { selected = -1; Cards.MoveCard(from, to); };
        // a card on sale can be pulled down into the hand to buy it
        offers.Dropped = (i, at) =>
        {
            var ray = cam.ScreenPointToRay(at);
            if (!new Plane(face.forward, face.position).Raycast(ray, out float d)) return false;
            var p = face.InverseTransformPoint(ray.GetPoint(d));
            return p.y < PlateY - 0.6f && p.x > CardsX - 6f && Buy(i);
        };
        tip = new CardTip("ShopTip", camera);
        sellPlate = CardCatalog.Add("SellPlate", face, "ui_plate", 320);
        sellPlate.transform.localScale = Vector3.one * 0.46f;
        sellText = new ToyText("SellText", face, 0.34f, 1.4f, 340);
        handCount = new ToyText("HandCount", face, 0.32f, 1.2f, 220);
        handCount.Root.localPosition = new Vector3(2.7f, -0.45f, -0.1f);
        root.gameObject.SetActive(false);
        shadow.gameObject.SetActive(false);
    }

    public IEnumerator Drop()
    {
        Layout();
        root.gameObject.SetActive(true);
        shadow.gameObject.SetActive(true);
        pressed = false;
        selected = -1;
        clock = 0f;
        landedAt = 99f;
        rerolled = null;
        dealAt = Time.time + FallTime + Bounce1;     // once the board has all but landed
        squash = 0f;
        for (int i = 0; i < parts.Length; i++) off[i] = vel[i] = 0f;
        lastY = topY;
        lastVel = 0f;
        float rise = topY - restY, total = FallTime + Bounce1 + Bounce2;
        bool hit1 = false, hit2 = false;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            if (!hit1 && t >= FallTime) { hit1 = true; Impact(1f); }
            if (!hit2 && t >= FallTime + Bounce1) { hit2 = true; Impact(0.5f); }
            squash = Mathf.Max(squash - Time.deltaTime / 0.22f, 0f);
            Step(restY + rise * Height(t));
            yield return null;
        }
        squash = 0f;
        Step(restY);
    }

    // Height above rest as a fraction of the whole drop: fall, then two ever lower bounces
    private static float Height(float t)
    {
        if (t < FallTime) { float k = t / FallTime; return 1f - k * k; }
        t -= FallTime;
        if (t < Bounce1) { float u = t / Bounce1; return Bounce1Height * 4f * u * (1f - u); }
        t -= Bounce1;
        if (t < Bounce2) { float u = t / Bounce2; return Bounce2Height * 4f * u * (1f - u); }
        return 0f;
    }

    // The board hits the ground: it squashes, shakes the slabs and starts swinging on its ropes
    private void Impact(float strength)
    {
        squash = strength;
        if (strength >= 1f) landedAt = clock;
        for (int i = 0; i < parts.Length; i++) vel[i] += strength * Kick[i];
    }

    public IEnumerator Wait(Action tick)
    {
        Waiting = true;
        pressed = false;
        while (!pressed)
        {
            tick?.Invoke();
            Step(restY);
            yield return null;
        }
        Waiting = false;
    }

    public IEnumerator Rise()
    {
        // One continuous curve (ease-in-back): a small wind-up dip that flows straight into the climb, so the slabs never see a jump in speed
        float rise = topY - restY;
        for (float t = 0f; t < RiseTime; t += Time.deltaTime)
        {
            float u = t / RiseTime;
            float k = 2f * u * u * u - u * u;
            squash = Mathf.Clamp(-k * 6f, 0f, 0.5f);     // squats while winding up, then lets go
            Step(restY + rise * k);
            yield return null;
        }
        squash = 0f;
        root.gameObject.SetActive(false);
        shadow.gameObject.SetActive(false);
    }

    public void Click(Vector2 screen)
    {
        if (!Waiting) return;
        for (int i = 0; i < plates.Count; i++)
            if (CardRow.Hit(cam, plates[i], screen)) { Buy(i); return; }
        if (CardRow.Hit(cam, sellPlate, screen)) { Sell(); return; }
        foreach (var hit in Physics.RaycastAll(cam.ScreenPointToRay(screen)))
        {
            if (hit.collider == skipHit)
            {
                pressed = true;
                pressedAt = Time.time;
                return;
            }
            if (hit.collider == rerollHit)
            {
                RerollRequested?.Invoke();
                return;
            }
        }
    }

    // The reroll button was pressed. Bought: the whole board shivers and the numbers pop.
    // Refused: the button itself shakes its head.
    public void Poke(bool bought)
    {
        rerollAt = Time.time;
        if (bought) { shuffleAt = Time.time; rerolled = state.Offers; }
        else denyAt = Time.time;
    }

    private bool Buy(int offer)
    {
        rerolled = null;
        string card = state.Offers[offer];
        if (!state.CanPay(CardCatalog.Price(card)) || state.Cards.Length >= state.CardSlots || !Cards.BuyCard(offer))
        {
            refusedAt = Time.time;
            return false;
        }
        bought = card;
        boughtFrom = offers.Card(offer).position;
        boughtSize = offers.Card(offer).localScale.x;
        return true;
    }

    private void Sell()
    {
        if (selected >= 0 && Cards.SellCard(selected)) selected = -1;
    }

    private void ShowCards()
    {
        if (state == null) return;
        // 0.6 in front of the frame, like the printed numbers
        face.position = parts[7].TransformPoint(new Vector3(0f, 0f, 0.6f));
        face.rotation = parts[7].rotation * Quaternion.Euler(0f, 180f, 0f);

        if (rerolled != null && rerolled != state.Offers) { rerolled = null; dealAt = Time.time; }   // the new offers are in
        offers.Show(state.Offers, Waiting);
        while (plates.Count < state.Offers.Length)
        {
            var plate = CardCatalog.Add("PricePlate", face, "ui_plate", 220);
            plate.transform.localScale = Vector3.one * 0.55f;
            plates.Add(plate);
            prices.Add(new ToyText("Price", face, 0.42f, 1.4f, 240));
        }
        float shake = Mathf.Clamp01(1f - (Time.time - refusedAt) / 0.4f);
        for (int i = 0; i < plates.Count; i++)
        {
            bool sold = i >= state.Offers.Length || state.Offers[i] == "";
            plates[i].gameObject.SetActive(!sold);
            prices[i].Root.gameObject.SetActive(!sold);
            if (sold) continue;
            // dealt: the card drops into its place, turning to face front and overshooting a little; its price pops with it
            float dealt = Mathf.Clamp01((Time.time - dealAt - i * DealGap) / DealTime), past = dealt - 1f;
            float pop = 1f + 2.7f * past * past * past + 1.7f * past * past;
            var card = offers.Card(i);
            card.localScale *= pop;
            card.localPosition += Vector3.up * (1f - dealt) * 0.9f;
            card.localRotation *= Quaternion.Euler(0f, (1f - dealt) * 90f, (1f - dealt) * 12f);
            plates[i].transform.localScale = Vector3.one * 0.55f * pop;
            prices[i].Root.localScale = Vector3.one * pop;
            int cost = CardCatalog.Price(state.Offers[i]);
            var at = new Vector3(CardsX + offers.Spot(i).x + Mathf.Sin(shake * 30f) * 0.08f * shake, PlateY, -0.1f);
            plates[i].transform.localPosition = at;
            prices[i].Root.localPosition = at + new Vector3(0f, 0f, -0.1f);
            prices[i].Set("BUY " + cost, state.CanPay(cost) && state.Cards.Length < state.CardSlots ? Gold : Broke);
        }

        if (selected >= state.Cards.Length) selected = -1;
        int arrived = bought == null ? -1 : Array.IndexOf(state.Cards, bought);
        if (arrived >= 0) { hand.Fly(arrived, boughtFrom, boughtSize); bought = null; }
        hand.Show(state.Cards, Waiting);
        handCount.Set($"{state.Cards.Length}/{state.CardSlots}", Chalk);
        ShowTip();
        sellPlate.gameObject.SetActive(selected >= 0);
        sellText.Root.gameObject.SetActive(selected >= 0);
        if (selected < 0) return;
        var tag = new Vector3(CardsX + hand.Spot(selected).x, HandY - 1.58f, -0.2f);
        sellPlate.transform.localPosition = tag;
        sellText.Root.localPosition = tag + new Vector3(0f, 0f, -0.1f);
        sellText.Set("SELL " + CardCatalog.SellValue(state.Cards[selected]), Gold);
    }

    private void ShowTip()
    {
        var row = offers.Hovered >= 0 ? offers : hand;
        var names = row == offers ? state.Offers : state.Cards;
        int i = offers.Dragging || hand.Dragging ? -1 : row.Hovered;
        bool shown = i >= 0 && i < names.Length && names[i] != "";
        tip.Show(shown ? row.Card(i).GetComponent<SpriteRenderer>() : null, shown ? names[i] : null);
    }

    public void SetInfo(RunState s)
    {
        state = s;
        bool can = s.CanPay(s.ShopPrice);
        price.Set(s.ShopPrice.ToString(), can ? new Color(1f, 0.82f, 0.28f) : new Color(1f, 0.35f, 0.3f));
        free.Set("FREE", new Color(0.6f, 1f, 0.5f));
        price.Root.gameObject.SetActive(s.ShopPrice > 0);
        free.Root.gameObject.SetActive(s.ShopPrice == 0);
        stats[0].Set($"HP {s.Hp}/{s.HpMax}", new Color(1f, 0.38f, 0.32f));
        stats[1].Set($"TOKENS {s.Tokens}/{s.TokenCap}", new Color(0.6f, 0.88f, 1f));
        stats[2].Set($"GOLD {s.Gold}", new Color(1f, 0.82f, 0.28f));
    }

    private void Layout()
    {
        float dist = Depth - cam.transform.position.z;
        float halfH = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfW = halfH * cam.aspect;
        scale = Mathf.Min(2f * halfH * Fill / BodyHeight, 2f * halfW * 0.97f / BodyWidth);
        var eye = cam.transform.position;
        restY = eye.y;
        topY = eye.y + halfH + HangBelow * scale;
        root.localScale = Vector3.one * scale;
        root.position = new Vector3(eye.x, restY, Depth);
    }

    private void Step(float y)
    {
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        clock += dt;
        float v = (y - lastY) / Mathf.Max(dt, 1e-4f);
        float accel = Mathf.Clamp((v - lastVel) / Mathf.Max(dt, 1e-4f), -300f, 300f) / scale;
        lastY = y;
        lastVel = v;

        // a bought reroll shivers the whole board side to side with a tiny hop
        float shuffle = (Time.time - shuffleAt) / 0.55f, deny = (Time.time - denyAt) / 0.4f;
        float shake = 0f, hop = 0f;
        if (shuffle < 1f)
        {
            shake = Mathf.Sin(shuffle * Mathf.PI * 7f) * 0.07f * (1f - shuffle);
            hop = Mathf.Sin(shuffle * Mathf.PI) * 0.025f;
        }
        root.position = new Vector3(cam.transform.position.x + shake * scale, y + hop * scale, Depth);
        float swing = 3f * Mathf.Exp(-1.6f * (clock - landedAt)) * Mathf.Sin(6.5f * (clock - landedAt));
        root.rotation = Quaternion.Euler(0f, 0f, clock > landedAt ? swing + (Waiting ? 0.5f * Mathf.Sin(Time.time * 1.3f) : 0f) : 0f);
        root.localScale = new Vector3(1f + 0.04f * squash, 1f - 0.07f * squash, 1f) * scale;

        float away = Mathf.Clamp01((y - restY) / Mathf.Max(topY - restY, 1e-3f));
        shadow.transform.position = new Vector3(root.position.x + 0.1f, restY - 0.18f, Depth + 0.25f);
        shadow.transform.localScale = new Vector3(BodyWidth * 1.32f, BodyHeight * 1.22f, 1f) * scale * (1f + 0.25f * away);
        shadow.color = new Color(0f, 0f, 0f, 0.85f * Mathf.Pow(1f - away, 1.5f));

        var over = Pointer.current != null && Waiting ? HoverTarget(Pointer.current.position.ReadValue()) : null;
        float k = Mathf.Min(1f, dt * 20f);
        hoverSkip += ((over == skipHit ? 1f : 0f) - hoverSkip) * k;
        hoverReroll += ((over == rerollHit ? 1f : 0f) - hoverReroll) * k;
        // Buttons always float in front of the board: hover lifts them further and grows them, a click squashes them back for a moment and lets them spring out again
        float[] push = new float[parts.Length], grow = new float[parts.Length];
        float tapSkip = Mathf.Clamp01(1f - (Time.time - pressedAt) / 0.3f), tapReroll = Mathf.Clamp01(1f - (Time.time - rerollAt) / 0.3f);
        push[0] = -(Lift + HoverLift * hoverSkip) + (Lift + HoverLift) * Mathf.Sin(tapSkip * Mathf.PI) * 0.5f;
        push[1] = -(Lift + HoverLift * hoverReroll) + (Lift + HoverLift) * Mathf.Sin(tapReroll * Mathf.PI) * 0.5f;
        grow[0] = 1f + 0.05f * hoverSkip - PressDip * Mathf.Sin(tapSkip * Mathf.PI);
        grow[1] = 1f + 0.05f * hoverReroll - PressDip * Mathf.Sin(tapReroll * Mathf.PI);
        for (int i = 0; i < parts.Length; i++)
        {
            float a = -Stiff[i] * off[i] - Damp * vel[i] - Gain * GainMul[i] * accel;
            vel[i] += a * dt;
            off[i] = Mathf.Clamp(off[i] + vel[i] * dt, -MaxOffset, MaxOffset);
            // the pieces hang under different parents, so the board's up / forward axes are re-expressed in each parent's space
            var par = parts[i].parent;
            Vector3 up = par.InverseTransformDirection(modelT.up), into = par.InverseTransformDirection(root.forward);   // into = away from the camera
            var rot = Quaternion.AngleAxis(off[i] * RollK[i], par.InverseTransformDirection(modelT.forward));
            parts[i].localRotation = rot * homeRot[i];
            parts[i].localScale = Vector3.one * (i < 2 ? grow[i] : 1f);
            Vector3 side = par.InverseTransformDirection(modelT.right);
            float sx = 0f;
            if (i == 1 && deny < 1f) sx = Mathf.Sin(deny * Mathf.PI * 7f) * 0.16f * (1f - deny);   // refused: the button shakes its head
            parts[i].localPosition = pivot[i] + rot * (homePos[i] - pivot[i]) + up * off[i] + side * sx + into * push[i];
        }
        PlaceNumber(price.Root, rerollPart, PriceSpot);
        PlaceNumber(free.Root, rerollPart, PriceSpot);
        ShowCards();
        for (int i = 0; i < stats.Length; i++) PlaceNumber(stats[i].Root, statsPart, StatSpot(i));
        float popK = Mathf.Clamp01(1f - (Time.time - shuffleAt) / 0.4f);
        price.Root.localScale = Vector3.one * (1f + 0.2f * popK * popK);
        stats[2].Root.localScale = Vector3.one * (1f + 0.08f * popK * popK);
    }

    private static Vector3 StatSpot(int row) => new Vector3(0f, 0.18f - 0.46f * row, 0.6f);

    private void PlaceNumber(Transform n, Transform part, Vector3 spot)
    {
        n.position = part.TransformPoint(spot);
        n.rotation = part.rotation * Quaternion.Euler(0f, 180f, 0f);
    }

    private Collider HoverTarget(Vector2 screen)
    {
        foreach (var hit in Physics.RaycastAll(cam.ScreenPointToRay(screen)))
            if (hit.collider == skipHit || hit.collider == rerollHit) return hit.collider;
        return null;
    }

    // Soft dark rounded box that sits behind the board and fades in as the board comes down
    private static SpriteRenderer MakeShadow()
    {
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float edge = Mathf.Min(1f - Mathf.Abs(x / (N - 1f) * 2f - 1f), 1f - Mathf.Abs(y / (N - 1f) * 2f - 1f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, edge / 0.45f)));
            }
        tex.Apply();
        var r = new GameObject("ShopShadow").AddComponent<SpriteRenderer>();
        r.sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        r.sortingOrder = -10;
        return r;
    }

    // "Part_Frame" = an empty under Sign_SHOP that takes the Solid.Frame / Decal.Frame meshes, so both move as one piece. A missing piece just stays still.
    private static Transform Group(Transform model, string name)
    {
        var found = Find(model, name);
        if (found != null || !name.StartsWith("Part_")) return found ?? new GameObject(name).transform;
        var body = Find(model, "Sign_SHOP");
        var g = new GameObject(name).transform;
        g.SetParent(body, false);
        var kids = new System.Collections.Generic.List<Transform>();
        foreach (Transform c in body) if (c.name.EndsWith("." + name.Substring(5))) kids.Add(c);
        foreach (var c in kids) c.SetParent(g, true);
        return g;
    }

    private static BoxCollider AddBox(Transform sign)
    {
        Bounds b = default;
        bool first = true;
        foreach (var r in sign.GetComponentsInChildren<Renderer>())
        {
            if (first) b = r.bounds;
            else b.Encapsulate(r.bounds);
            first = false;
        }
        var box = sign.gameObject.AddComponent<BoxCollider>();
        box.center = sign.InverseTransformPoint(b.center);
        box.size = new Vector3(b.size.x, b.size.y, Mathf.Max(b.size.z, 0.6f));
        return box;
    }

    private static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = Find(c, name);
            if (found != null) return found;
        }
        return null;
    }
}
