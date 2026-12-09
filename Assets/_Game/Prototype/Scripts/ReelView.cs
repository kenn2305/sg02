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
    private readonly Dictionary<int, (Mesh mesh, Material[] mats)> originals = new();
    private bool faded;
    private int paintedTarget = -1;
    private Material paintOriginal;
    private RenderTexture paintTexture;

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

    // Stamps the level's target icon (alpha-cut atlas, tile s = texture slot s) onto the blank jackpot slots of a boss drum.
    // Texture slot of face f is (4 - f) mod 8; the target board shows target t as atlas slot (6 - t) mod 8; slots are 512 px wide.
    public void Retarget(int target, Texture icons, int[] jackpotFaces)
    {
        if (target == paintedTarget || icons == null) return;
        paintedTarget = target;
        var r = drum.GetComponent<Renderer>();
        int at = sets.FindIndex(x => x.r == r);
        paintOriginal ??= sets[at].solid[0];
        var baseTex = paintOriginal.mainTexture;
        if (paintTexture != null) paintTexture.Release();
        paintTexture = new RenderTexture(baseTex.width, baseTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, anisoLevel = 8,   // the stock drum textures are mipmapped; without this the stamped faces look soft
        };
        Graphics.Blit(baseTex, paintTexture);

        float slot = baseTex.width / 8f, from = (((6 - target) % 8 + 8) % 8) * slot;
        var prev = RenderTexture.active;
        RenderTexture.active = paintTexture;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, paintTexture.width, paintTexture.height, 0);
        foreach (int face in jackpotFaces)
        {
            float to = (((4 - face) % 8 + 8) % 8) * slot - slot / 2f;
            // slot 0 straddles the texture's wrap, so its left half is drawn again at the far end
            Graphics.DrawTexture(new Rect(to, 0, slot, paintTexture.height), icons, new Rect(from / icons.width, 0, slot / icons.width, 1f), 0, 0, 0, 0);
            if (to < 0f) Graphics.DrawTexture(new Rect(to + paintTexture.width, 0, slot, paintTexture.height), icons, new Rect(from / icons.width, 0, slot / icons.width, 1f), 0, 0, 0, 0);
        }
        GL.PopMatrix();
        RenderTexture.active = prev;
        paintTexture.GenerateMips();

        var m = new Material(paintOriginal) { mainTexture = paintTexture };
        sets[at] = (r, new[] { m }, new[] { FadeCopy(m) });
        r.sharedMaterials = faded ? sets[at].fade : sets[at].solid;
    }

    public void Reface(int face, Mesh mesh, Material[] mats)
    {
        var sym = drum.Find("Sym_" + face);
        var r = sym.GetComponent<Renderer>();
        var filter = sym.GetComponent<MeshFilter>();
        int at = sets.FindIndex(s => s.r == r);
        if (mesh == null)
        {
            if (!originals.TryGetValue(face, out var o)) return;
            mesh = o.mesh;
            mats = o.mats;
            originals.Remove(face);
        }
        else if (!originals.ContainsKey(face)) originals[face] = (filter.sharedMesh, sets[at].solid);

        filter.sharedMesh = mesh;
        var fade = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++) fade[i] = FadeCopy(mats[i]);
        sets[at] = (r, mats, fade);
        r.sharedMaterials = faded ? fade : mats;
        r.SetPropertyBlock(null);

        int id = Shader.PropertyToID("_BaseColor");
        parts.RemoveAll(p => p.r == r);
        for (int i = 0; i < mats.Length; i++) parts.Add((r, i, id, mats[i].GetColor(id)));
    }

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