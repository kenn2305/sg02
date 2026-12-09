using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class LevelBoxes
{
    private readonly Dictionary<long, ReelState> reels = new();
    private readonly HashSet<long> solved = new();

    public long Level { get; private set; }
    public long Count { get; private set; }
    public int Target { get; private set; }
    public JObject Kinds { get; private set; } = new JObject();
    public long Frontier { get; private set; }
    public long LastSolved { get; private set; } = -1;

    public ICollection<long> Solved => solved;
    public IEnumerable<ReelState> Reels => reels.Values;

    public void Build(RunState state)
    {
        Level = state.Level;
        Count = state.ReelCount;
        Target = state.Target;
        Kinds = Copy(state.Kinds);
        reels.Clear();
        solved.Clear();
        Frontier = 0;
        LastSolved = -1;
        foreach (long box in Numbers(state.Done)) MarkSolved(box);
        if (state.LastMiss >= 0 && state.LastMiss < Count) Get(state.LastMiss).SetWrong();
    }

    public static JObject Copy(JObject source) => source != null ? (JObject)source.DeepClone() : new JObject();

    public static IEnumerable<long> Numbers(JObject map)
    {
        if (map == null) yield break;
        foreach (var p in map.Properties())
            if (long.TryParse(p.Name, out long box)) yield return box;
    }

    public string KindId(long box) => (string)Kinds[box.ToString()];
    public BoxKind KindOf(long box) => BoxKind.Of(KindId(box));

    public void SetKind(long box, string id)
    {
        if (id == null) Kinds.Remove(box.ToString());
        else Kinds[box.ToString()] = id;
    }

    public bool IsSolved(long box) => solved.Contains(box);

    public void MarkSolved(long box)
    {
        solved.Add(box);
        LastSolved = Math.Max(LastSolved, box);
        while (solved.Contains(Frontier)) Frontier++;
    }

    public void Revive(long box)
    {
        solved.Remove(box);
        reels.Remove(box);
        Frontier = Math.Min(Frontier, box);
        LastSolved = -1;
        foreach (long other in solved) LastSolved = Math.Max(LastSolved, other);
    }

    public ReelState Get(long box)
    {
        if (reels.TryGetValue(box, out var reel)) return reel;
        reel = new ReelState(PhaseOf(box), UnityEngine.Random.value * 8, KindOf(box).Faces);
        if (!KindOf(box).IsSpecial && solved.Contains(box)) reel.SetDone(Target);
        return reels[box] = reel;
    }

    private static int PhaseOf(long box) => (int)(((ulong)box * 11400714819323198485UL) >> 61);
}
