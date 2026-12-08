using UnityEngine;

// Toy pieces thrown around a box when its drum lands. Each effect has its own shape, colour and motion.
public class ToyBurst : MonoBehaviour
{
    const int Pieces = 90;

    static readonly Color[] Colors =
    {
        new Color(0.85f, 0.18f, 0.12f), new Color(1f, 0.78f, 0.15f), new Color(0.2f, 0.45f, 0.9f),
        new Color(0.3f, 0.7f, 0.25f), new Color(0.95f, 0.9f, 0.75f),
        new Color(0.45f, 0.5f, 0.62f), new Color(0.45f, 0.95f, 0.15f),
    };
    const int Red = 0, Gold = 1, Cream = 4, Steel = 5, Venom = 6;

    struct Piece
    {
        public Transform at;
        public MeshFilter mesh;
        public Renderer look;
        public Vector3 velocity, spin, shape;
        public float delay, gravity;
    }

    readonly Piece[] pieces = new Piece[Pieces];
    Material[] mats;
    Mesh cube, ball, disc;
    float age, life;
    int count;
    bool plain;

    // source: any lit material of the game, so the shader is present in builds
    public void Init(Material source)
    {
        mats = new Material[Colors.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            mats[i] = new Material(source) { name = "ToyBurst " + i };
            mats[i].SetTexture("_BaseMap", Texture2D.whiteTexture);
            mats[i].SetColor("_BaseColor", Colors[i] * 2.4f);     // brighter than the boxes: the scene is dim
        }
        ball = MeshOf(PrimitiveType.Sphere);
        disc = MeshOf(PrimitiveType.Cylinder);
        cube = MeshOf(PrimitiveType.Cube);

        for (int i = 0; i < Pieces; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            pieces[i] = new Piece { at = go.transform, mesh = go.GetComponent<MeshFilter>(), look = go.GetComponent<Renderer>() };
        }
    }

    static Mesh MeshOf(PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Destroy(go);
        return mesh;
    }

    // effect: null for a plain correct stop, otherwise a jackpot ("win"), a Boss or Mini boss effect, or a Special reward
    public void Play(Vector3 position, string effect = null)
    {
        Clear();
        age = 0f;
        plain = effect == null;
        count = effect == "win" || effect == "rain" ? Pieces : plain ? 36 : 48;
        life = effect == "win" ? 2.4f : plain ? 1.3f : ReelAnim.IsBossEffect(effect) ? 2.1f : 1.6f;
        // heal pieces come in pairs that cross into a plus sign
        var pair = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.PI * 2f * i / count + Random.Range(-0.15f, 0.15f);
            var round = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            var p = pieces[i];
            var mesh = cube;
            int colour = i % 5;
            float size = Random.Range(0.07f, 0.15f), gravity = 11f, delay = 0f;
            var shape = Vector3.one;
            var from = position + round * 0.5f;
            var velocity = new Vector3(round.x * Random.Range(2f, 4.5f), round.y * Random.Range(2f, 3.5f) + 2.5f, Random.Range(-1.5f, 0.3f));
            switch (effect)
            {
                case "red_sword":    // two cuts, one each way
                    shape = new Vector3(3.4f, 0.3f, 0.3f); colour = i % 5 == 0 ? Cream : Red;
                    float side = i % 2 == 0 ? 1f : -1f, cut = Random.Range(-1.5f, 1.5f);
                    from = position + new Vector3(cut, cut * 0.7f * side, -0.3f);
                    velocity = new Vector3(Random.Range(2f, 6f) * side, Random.Range(-1f, 3f), Random.Range(-1f, 0f));
                    delay = i % 2 == 0 ? 0.15f : 0.6f;
                    break;
                case "card_collector":   // cards pulled in from both sides
                    shape = new Vector3(1.4f, 2f, 0.12f); colour = i % 3 == 0 ? Red : Cream; size = 0.17f; gravity = 0f;
                    from = position + new Vector3((i % 2 == 0 ? 3.6f : -3.6f), Random.Range(-1.5f, 1.8f), -0.2f);
                    velocity = (position - from) * 1.5f;
                    delay = Random.Range(0f, 0.8f);
                    break;
                case "haunted":      // pale spirits circling the box
                    mesh = ball; colour = Cream; size = Random.Range(0.08f, 0.2f); gravity = -0.6f;
                    shape = new Vector3(1f, 1.5f, 1f);
                    from = position + new Vector3(round.x * 1.6f, round.y * 0.9f, -0.3f);
                    velocity = new Vector3(-round.y * 1.6f, round.x * 1.1f, 0f);
                    delay = Random.Range(0f, 0.7f);
                    break;
                case "zombie":       // rotten chunks erupting from under the box
                    colour = i % 3 == 0 ? Steel : i % 3 == 1 ? 3 : Venom; size = Random.Range(0.1f, 0.2f);
                    from = position + new Vector3(Random.Range(-1.3f, 1.3f), -1.3f, Random.Range(-0.5f, 0f));
                    velocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(3f, 7f), Random.Range(-0.8f, 0f));
                    delay = Random.Range(0f, 1.1f);
                    break;
                case "imposter":     // red blocks that blink into place around it
                    colour = i % 4 == 0 ? Steel : Red; shape = new Vector3(2f, 0.7f, 0.7f); gravity = 0f;
                    from = position + new Vector3(Random.Range(-2f, 2f), Random.Range(-1.4f, 1.6f), -0.4f);
                    velocity = new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f);
                    delay = Random.Range(0f, 1.4f);
                    break;
                case "gold":         // coins raining on the box
                    mesh = disc; shape = new Vector3(1f, 0.14f, 1f); colour = Gold; size = Random.Range(0.15f, 0.24f); gravity = 9f;
                    from = position + new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(2f, 2.8f), -0.3f);
                    velocity = new Vector3(0f, Random.Range(-1.5f, 0f), 0f);
                    delay = Random.Range(0f, 0.6f);
                    break;
                case "pack":         // a hand of cards fanning out
                    shape = new Vector3(1.4f, 2f, 0.12f); colour = i % 3 == 0 ? 2 : i % 3 == 1 ? Red : Cream; size = 0.16f; gravity = 3f;
                    float fan = Mathf.PI * (i % 12) / 11f;
                    velocity = new Vector3(Mathf.Cos(fan) * 3.4f, Mathf.Sin(fan) * 3f + 0.6f, -0.3f);
                    from = position + new Vector3(0f, 0.3f, -0.3f);
                    delay = i / 12 * 0.18f;
                    break;
                case "heal":         // plus signs floating up
                    if (i % 2 == 0) pair = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(-1f, 0.6f), Random.Range(0.6f, 1.6f));
                    colour = 3; size = 0.12f; gravity = -0.8f;
                    shape = i % 2 == 0 ? new Vector3(2.2f, 0.65f, 0.65f) : new Vector3(0.65f, 2.2f, 0.65f);
                    from = position + new Vector3(pair.x, pair.y, -0.4f);
                    velocity = new Vector3(0f, pair.z, 0f);
                    delay = i / 2 * 0.025f;
                    break;
                case "tokens":       // tokens flying up to the token bar
                    colour = Gold; shape = new Vector3(0.9f, 1.4f, 0.5f); size = 0.14f; gravity = 0f;
                    from = position + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.5f, 0.8f), -0.3f);
                    velocity = new Vector3(Random.Range(-6.5f, -5f), Random.Range(2.8f, 3.8f), 0f);
                    delay = Random.Range(0f, 0.7f);
                    break;
                case "complete":     // a blue shock ring that sweeps the other boxes
                    colour = i % 4 == 0 ? Cream : 2; size = 0.14f; gravity = 0f; shape = new Vector3(1.6f, 0.7f, 0.7f);
                    from = position + round * 0.7f;
                    velocity = new Vector3(round.x * 7f, round.y * 3.5f, 0f);
                    delay = i % 2 * 0.25f;
                    break;
                case "rain":         // Super: it keeps raining tokens
                    colour = i % 4 == 0 ? 2 : Gold; shape = new Vector3(0.45f, 1.8f, 0.45f); size = 0.11f; gravity = 6f;
                    from = position + new Vector3(Random.Range(-5f, 5f), Random.Range(2.5f, 3.5f), -0.3f);
                    velocity = new Vector3(0f, -3f, 0f);
                    delay = Random.Range(0f, 1f);
                    break;
                case "win":          // a fountain of coins that keeps pouring
                    mesh = disc; shape = new Vector3(1f, 0.14f, 1f); size = Random.Range(0.16f, 0.26f);
                    colour = i % 6 == 0 ? Cream : Gold;
                    from = position + new Vector3(Random.Range(-0.3f, 0.3f), 0.6f, 0f);
                    velocity = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(4.5f, 8f), Random.Range(-1.5f, 0.3f));
                    delay = Random.Range(0f, 1.1f);
                    break;
                case "sword":        // red slivers flung along the cut
                    shape = new Vector3(2.8f, 0.28f, 0.28f); colour = i % 4 == 0 ? Cream : Red;
                    float along = Random.Range(-1.2f, 1.2f);
                    from = position + new Vector3(along, along * 0.7f, -0.2f);
                    velocity = new Vector3(Random.Range(2f, 6f), Random.Range(-1f, 3f), Random.Range(-1f, 0f));
                    delay = 0.12f;
                    break;
                case "coin_thief":   // the coins drop out and are dragged off to the side
                    mesh = disc; shape = new Vector3(1f, 0.14f, 1f); colour = Gold; size = Random.Range(0.13f, 0.2f);
                    from = position + new Vector3(Random.Range(-0.5f, 0.5f), -0.2f, 0f);
                    velocity = new Vector3(Random.Range(-5.5f, -1.5f), Random.Range(-0.5f, 1.5f), Random.Range(-0.6f, 0.2f));
                    delay = Random.Range(0.3f, 1f); gravity = 7f;
                    break;
                case "card_lock":    // iron links snap shut around the box
                    colour = Steel; size = Random.Range(0.11f, 0.17f); shape = new Vector3(1.4f, 0.8f, 0.8f); gravity = 0f;
                    from = position + new Vector3(round.x * 2.4f, round.y * 1.5f, -0.2f);
                    velocity = new Vector3(-round.x * 3.2f, -round.y * 2f, 0f);
                    delay = i % 2 * 0.45f;
                    break;
                case "skull":        // pale bones drift up from under the box
                    colour = Cream; shape = new Vector3(0.45f, 1.9f, 0.45f); gravity = -1.2f;
                    from = position + new Vector3(Random.Range(-1.4f, 1.4f), -1.2f, Random.Range(-0.4f, 0f));
                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.8f), 0f);
                    delay = Random.Range(0f, 0.7f);
                    break;
                case "poison":       // green bubbles rise
                    mesh = ball; colour = Venom; size = Random.Range(0.08f, 0.24f); gravity = -2.2f;
                    from = position + new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(-0.8f, 0.4f), -0.2f);
                    velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.2f, 1.4f), Random.Range(-0.4f, 0f));
                    delay = Random.Range(0f, 0.8f);
                    break;
            }
            p.mesh.sharedMesh = mesh;
            p.look.sharedMaterial = mats[colour];
            p.at.position = from;
            bool still = effect == "sword" || effect == "red_sword" || effect == "heal" || effect == "imposter" || effect == "rain";
            p.at.rotation = effect == "sword" ? Quaternion.Euler(0f, 0f, 35f) : effect == "red_sword" ? Quaternion.Euler(0f, 0f, i % 2 == 0 ? 35f : -35f)
                : still ? Quaternion.identity : Random.rotation;
            p.velocity = velocity;
            p.spin = still ? Vector3.zero : Random.insideUnitSphere * 540f;
            p.shape = shape * (size * (plain ? 1f : 1.4f));
            p.delay = delay;
            p.gravity = gravity;
            pieces[i] = p;
        }
    }

    public void Clear()
    {
        count = 0;
        foreach (var p in pieces) p.at.gameObject.SetActive(false);
    }

    void Update()
    {
        if (count == 0) return;
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life) { Clear(); return; }

        // the plain burst keeps its small look (this starts at 0.4); effects stay full size, then shrink away at the end
        float fade = plain ? 1f - Mathf.SmoothStep(0.6f, 1f, age / life) : Mathf.Clamp01((1f - age / life) / 0.4f);
        for (int i = 0; i < count; i++)
        {
            if (age < pieces[i].delay) continue;
            var at = pieces[i].at;
            if (!at.gameObject.activeSelf) at.gameObject.SetActive(true);
            pieces[i].velocity.y -= pieces[i].gravity * dt;
            at.position += pieces[i].velocity * dt;
            at.Rotate(pieces[i].spin * dt, Space.Self);
            at.localScale = pieces[i].shape * fade;
        }
    }
}
