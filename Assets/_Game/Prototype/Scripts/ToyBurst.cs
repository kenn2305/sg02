using UnityEngine;

public class ToyBurst : MonoBehaviour
{
    private const int Capacity = 90;

    private sealed class Piece
    {
        private Vector3 velocity, spin, shape;
        private float delay, gravity;

        public Piece(GameObject owner)
        {
            At = owner.transform;
            Mesh = owner.GetComponent<MeshFilter>();
            Look = owner.GetComponent<Renderer>();
        }

        public Transform At { get; }
        public MeshFilter Mesh { get; }
        public Renderer Look { get; }

        public void Launch(in BurstPiece made, float scale)
        {
            At.position = made.From;
            At.rotation = made.Still ? Quaternion.Euler(0f, 0f, made.Tilt) : Random.rotation;
            velocity = made.Velocity;
            spin = made.Still ? Vector3.zero : Random.insideUnitSphere * 540f;
            shape = made.Shape * (made.Size * scale);
            delay = made.Delay;
            gravity = made.Gravity;
        }

        public void Fly(float age, float dt, float fade)
        {
            if (age < delay) return;
            if (!At.gameObject.activeSelf) At.gameObject.SetActive(true);
            velocity.y -= gravity * dt;
            At.position += velocity * dt;
            At.Rotate(spin * dt, Space.Self);
            At.localScale = shape * fade;
        }
    }

    private readonly Piece[] pieces = new Piece[Capacity];
    private Material[] mats;
    private Mesh[] meshes;
    private EffectLook playing;
    private float age;
    private int count;

    public void Init(Material source)
    {
        mats = new Material[PieceColor.All.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            mats[i] = new Material(source) { name = "ToyBurst " + i };
            mats[i].SetTexture("_BaseMap", Texture2D.whiteTexture);
            mats[i].SetColor("_BaseColor", PieceColor.All[i] * 2.4f);
        }
        meshes = new[] { MeshOf(PrimitiveType.Cube), MeshOf(PrimitiveType.Sphere), MeshOf(PrimitiveType.Cylinder) };

        for (int i = 0; i < Capacity; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            pieces[i] = new Piece(go);
        }
    }

    private static Mesh MeshOf(PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Destroy(go);
        return mesh;
    }

    public void Play(Vector3 position, EffectLook effect)
    {
        Clear();
        playing = effect;
        age = 0f;
        count = Mathf.Min(effect.Pieces, Capacity);
        for (int i = 0; i < count; i++) Launch(i, position, effect);
    }

    private void Launch(int i, Vector3 position, EffectLook effect)
    {
        float angle = Mathf.PI * 2f * i / count + Random.Range(-0.15f, 0.15f);
        var round = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        var made = new BurstPiece
        {
            Colour = i % 5,
            Size = Random.Range(0.07f, 0.15f),
            Gravity = 11f,
            Shape = Vector3.one,
            From = position + round * 0.5f,
            Velocity = new Vector3(round.x * Random.Range(2f, 4.5f), round.y * Random.Range(2f, 3.5f) + 2.5f, Random.Range(-1.5f, 0.3f)),
        };
        effect.Shape(ref made, i, position, round);

        var piece = pieces[i];
        piece.Mesh.sharedMesh = meshes[(int)made.Mesh];
        piece.Look.sharedMaterial = mats[made.Colour];
        piece.Launch(made, effect.PieceScale);
    }

    public void Clear()
    {
        count = 0;
        foreach (var piece in pieces) piece.At.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (count == 0) return;
        float dt = Time.deltaTime;
        age += dt;
        if (age >= playing.Life)
        {
            Clear();
            return;
        }

        float fade = playing.Fade(age / playing.Life);
        for (int i = 0; i < count; i++) pieces[i].Fly(age, dt, fade);
    }
}
