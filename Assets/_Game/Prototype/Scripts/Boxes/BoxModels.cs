using System;
using System.Collections.Generic;
using UnityEngine;

public class BoxModels
{
    private const int BakedShift = 6;

    private readonly List<GameObject> prefabs = new();
    private readonly Dictionary<BoxModelSet, int[]> sets = new();
    private readonly GameObject fallback;
    private readonly Transform parent;
    private readonly Camera cam;
    private readonly Quaternion baseRotation;
    private ReelView[][] pool;

    public BoxModels(GameObject fallback, Transform parent, Camera cam, Quaternion baseRotation)
    {
        this.fallback = fallback;
        this.parent = parent;
        this.cam = cam;
        this.baseRotation = baseRotation;
    }

    public void Register(BoxModelSet set, params GameObject[] looks)
    {
        if (looks == null || looks.Length == 0 || Array.TrueForAll(looks, g => g == null)) looks = new[] { fallback };
        var ids = new List<int>();
        foreach (var look in looks)
        {
            if (look == null) continue;
            int id = prefabs.IndexOf(look);
            if (id < 0)
            {
                prefabs.Add(look);
                id = prefabs.Count - 1;
            }
            ids.Add(id);
        }
        sets[set] = ids.ToArray();
    }

    public void CreateSlots(int slots)
    {
        pool = new ReelView[slots][];
        for (int k = 0; k < slots; k++) pool[k] = new ReelView[prefabs.Count];
    }

    public int IdOf(long box, long level, BoxKind kind)
    {
        var set = sets[kind.Models];
        ulong hash = (ulong)box * 11400714819323198485UL ^ (ulong)level * 14029467366897019727UL;
        hash ^= hash >> 31;
        return set[(int)((hash >> 20) % (ulong)set.Length)];
    }

    public int Target { get; set; }

    public ReelView View(int slot, int model)
    {
        var view = pool[slot][model];
        if (view == null) view = Create(slot, model);
        if (Uses(BoxModelSet.Boss, model)) view.Retarget(Target, TargetTexture, BossJackpot);
        else if (Uses(BoxModelSet.MiniBoss, model)) view.Retarget(Target, TargetTexture, MiniJackpot);
        return view;
    }

    private static readonly int[] BossJackpot = Drums.BossFaces.Jackpot, MiniJackpot = Drums.MiniBossFaces.Jackpot;
    public Texture TargetTexture { get; set; }

    private ReelView Create(int slot, int model)
    {
        bool baked = Uses(BoxModelSet.Normal, model);
        bool eightFaced = Uses(BoxModelSet.MiniBoss, model) || Uses(BoxModelSet.Boss, model);
        return pool[slot][model] = new ReelView(prefabs[model], parent, cam, baseRotation, baked ? BakedShift : 0, eightFaced ? 8 : 0);
    }

    private bool Uses(BoxModelSet set, int model) => Array.IndexOf(sets[set], model) >= 0;

    public void Hide(int slot, int keep = -1, int alsoKeep = -1)
    {
        for (int m = 0; m < pool[slot].Length; m++)
            if (m != keep && m != alsoKeep) pool[slot][m]?.Hide();
    }

    public void HideAll()
    {
        for (int slot = 0; slot < pool.Length; slot++) Hide(slot);
    }
}
