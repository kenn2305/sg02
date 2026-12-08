using System.Collections.Generic;
using UnityEngine;

public class ReelView
{
    public Transform Root { get; }
    private readonly Transform drum;
    private readonly Quaternion drumBase;
    private readonly float angle0, step, front;
    private readonly int faces;
    private readonly int symbolShift;
    private readonly List<(Renderer r, int i, int id, Color c)> parts = new();
    private readonly List<(Renderer r, Material[] solid, Material[] fade)> sets = new();
    private bool faded;

    private static readonly MaterialPropertyBlock mpb = new();
    private static readonly Dictionary<Material, Material> fadeCache = new();

    public ReelView(GameObject prefab, Transform parent, Camera cam, Quaternion baseRot, int symbolShift = 0, int drumFaces = 0)
    {
        this.symbolShift = symbolShift;
        Root = Object.Instantiate(prefab, parent).transform;
        Root.localRotation = baseRot;
        drum = FindDeep(Root, "Drum");
        drumBase = drum.localRotation;
        faces = 0;
        foreach (Transform t in drum) if (t.name.StartsWith("Sym_")) faces++;
        if (faces < 2) faces = 8;
        angle0 = AngleX(drum.Find("Sym_0").localPosition);
        step = Mathf.DeltaAngle(angle0, AngleX(drum.Find("Sym_1").localPosition));
        if (drumFaces > 0)
        {
            faces = drumFaces;
            angle0 = 180f;
            step = -360f / drumFaces;
        }
        front = AngleX(Quaternion.Inverse(drum.parent.rotation * drumBase) * -cam.transform.forward);

        int id = Shader.PropertyToID("_BaseColor");
        foreach (var r in Root.GetComponentsInChildren<Renderer>())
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
        Root.gameObject.SetActive(false);
    }

    public void Hide() => Root.gameObject.SetActive(false);

    public void Show(double offset, int phase, Vector3 pos, float yaw, float scale,
                     float bright, float alpha, Quaternion baseRot, Color bg, ReelPose pose)
    {
        Root.gameObject.SetActive(true);
        Root.localPosition = pos + pose.Move * scale;
        Root.localRotation = Quaternion.Euler(pose.Euler) * Quaternion.Euler(0, yaw, 0) * baseRot;
        Root.localScale = pose.Squash * scale;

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
            c = Color.Lerp(c, c * pose.Tint, pose.TintAmount);
            c.a = alpha;
            p.r.GetPropertyBlock(mpb, p.i);
            mpb.SetColor(p.id, c);
            p.r.SetPropertyBlock(mpb, p.i);
        }
    }

    private static float AngleX(Vector3 v) => Mathf.Atan2(v.z, v.y) * Mathf.Rad2Deg;

    private static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = FindDeep(c, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Material FadeCopy(Material src)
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