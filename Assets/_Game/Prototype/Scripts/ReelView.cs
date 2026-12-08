using System.Collections.Generic;
using UnityEngine;

public class ReelView
{
    public readonly Transform root;
    readonly Transform drum;
    readonly Quaternion drumBase;
    readonly float angle0, step, front;
    // faces round the drum: 8 for a normal box, fewer for Special, Debuff and Boss boxes
    readonly int faces;
    // turns the drum so this model shows the same picture as the original reel for the same symbol
    readonly int symbolShift;
    readonly List<(Renderer r, int i, int id, Color c)> parts = new();
    readonly List<(Renderer r, Material[] solid, Material[] fade)> sets = new();
    bool faded;

    static readonly MaterialPropertyBlock mpb = new();
    static readonly Dictionary<Material, Material> fadeCache = new();

    // drumFaces: for drums repainted with another number of pictures than the model has Sym_ markers
    public ReelView(GameObject prefab, Transform parent, Camera cam, Quaternion baseRot, int symbolShift = 0, int drumFaces = 0)
    {
        this.symbolShift = symbolShift;
        root = Object.Instantiate(prefab, parent).transform;
        root.localRotation = baseRot;
        drum = FindDeep(root, "Drum");
        drumBase = drum.localRotation;
        faces = 0;
        foreach (Transform t in drum) if (t.name.StartsWith("Sym_")) faces++;
        if (faces < 2) faces = 8;
        angle0 = AngleX(drum.Find("Sym_0").localPosition);
        step = Mathf.DeltaAngle(angle0, AngleX(drum.Find("Sym_1").localPosition));
        if (drumFaces > 0)
        {
            // the repainted drums share one layout (picture 0 at 180 degrees), whatever the old model had
            faces = drumFaces;
            angle0 = 180f;
            step = -360f / drumFaces;
        }
        front = AngleX(Quaternion.Inverse(drum.parent.rotation * drumBase) * -cam.transform.forward);

        int id = Shader.PropertyToID("_BaseColor");
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var solid = r.sharedMaterials;
            var fade = new Material[solid.Length];
            for (int i = 0; i < solid.Length; i++)
            {
                fade[i] = FadeCopy(solid[i]);
                parts.Add((r, i, id, solid[i].GetColor(id)));
            }
            sets.Add((r, solid, fade));
        }
        root.gameObject.SetActive(false);
    }

    public void Hide() => root.gameObject.SetActive(false);

    public void Show(double offset, int phase, Vector3 pos, float yaw, float scale,
                     float bright, float alpha, Quaternion baseRot, Color bg, ReelPose pose)
    {
        root.gameObject.SetActive(true);
        root.localPosition = pos + pose.move * scale;
        root.localRotation = Quaternion.Euler(pose.euler) * Quaternion.Euler(0, yaw, 0) * baseRot;
        root.localScale = pose.squash * scale;

        double om = (offset + phase + symbolShift) % faces;
        if (om < 0) om += faces;
        drum.localRotation = drumBase * Quaternion.AngleAxis((float)(front - angle0 - om * step), Vector3.right);

        bool f = alpha < 0.9999f;
        if (f != faded)
        {
            faded = f;
            foreach (var s in sets) s.r.sharedMaterials = f ? s.fade : s.solid;
        }

        foreach (var p in parts)
        {
            var c = Color.Lerp(bg, p.c, bright);
            c = Color.Lerp(c, c * pose.tint, pose.tintAmount);
            c.a = alpha;
            p.r.GetPropertyBlock(mpb, p.i);
            mpb.SetColor(p.id, c);
            p.r.SetPropertyBlock(mpb, p.i);
        }
    }

    static float AngleX(Vector3 v) => Mathf.Atan2(v.z, v.y) * Mathf.Rad2Deg;

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = FindDeep(c, name);
            if (found != null) return found;
        }
        return null;
    }

    static Material FadeCopy(Material src)
    {
        if (fadeCache.TryGetValue(src, out var m)) return m;
        m = new Material(src) { name = src.name + " (Fade)" };
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 0);
        m.SetFloat("_ZWrite", 1);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return fadeCache[src] = m;
    }
}