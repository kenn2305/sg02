using UnityEngine;

// Small burst of toy blocks thrown out of a box after a correct stop.
public class ToyBurst : MonoBehaviour
{
    const int Pieces = 36;
    const float Life = 1.3f, Gravity = 11f;

    static readonly Color[] Colors =
    {
        new Color(0.85f, 0.18f, 0.12f), new Color(1f, 0.78f, 0.15f), new Color(0.2f, 0.45f, 0.9f),
        new Color(0.3f, 0.7f, 0.25f), new Color(0.95f, 0.9f, 0.75f),
    };

    readonly Transform[] pieces = new Transform[Pieces];
    readonly Vector3[] velocity = new Vector3[Pieces];
    readonly Vector3[] spin = new Vector3[Pieces];
    readonly float[] size = new float[Pieces];
    float age = Life;

    // source: any lit material of the game, so the shader is present in builds
    public void Init(Material source)
    {
        var mats = new Material[Colors.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            mats[i] = new Material(source) { name = "ToyBurst " + i };
            mats[i].SetTexture("_BaseMap", Texture2D.whiteTexture);
            mats[i].SetColor("_BaseColor", Colors[i]);
        }

        for (int i = 0; i < Pieces; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = cube.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            cube.GetComponent<Renderer>().sharedMaterial = mats[i % mats.Length];
            pieces[i] = cube.transform;
            pieces[i].SetParent(transform, false);
            cube.SetActive(false);
        }
    }

    public void Play(Vector3 position)
    {
        age = 0f;
        for (int i = 0; i < Pieces; i++)
        {
            float a = Mathf.PI * 2f * i / Pieces + Random.Range(-0.15f, 0.15f);
            pieces[i].position = position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.5f;
            pieces[i].rotation = Random.rotation;
            velocity[i] = new Vector3(Mathf.Cos(a) * Random.Range(2f, 4.5f), Mathf.Sin(a) * Random.Range(2f, 3.5f) + 2.5f, Random.Range(-1.5f, 0.3f));
            spin[i] = Random.insideUnitSphere * 540f;
            size[i] = Random.Range(0.07f, 0.15f);
            pieces[i].gameObject.SetActive(true);
        }
    }

    public void Clear()
    {
        age = Life;
        foreach (var p in pieces) p.gameObject.SetActive(false);
    }

    void Update()
    {
        if (age >= Life) return;
        float dt = Time.deltaTime;
        age += dt;
        if (age >= Life) { Clear(); return; }

        float fade = 1f - Mathf.SmoothStep(0.6f, 1f, age / Life);
        for (int i = 0; i < Pieces; i++)
        {
            velocity[i].y -= Gravity * dt;
            pieces[i].position += velocity[i] * dt;
            pieces[i].Rotate(spin[i] * dt, Space.Self);
            pieces[i].localScale = Vector3.one * (size[i] * fade);
        }
    }
}
