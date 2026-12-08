using System.Collections.Generic;
using UnityEngine;

public enum BoxModelSet { Normal, MiniBoss, Boss, Special, Super, Imposter }

public sealed class BoxKind
{
    public string Id { get; private set; }
    public string Title { get; private set; }
    public Color TitleColor { get; private set; } = Color.white;
    public int Faces { get; private set; } = 8;
    public BoxModelSet Models { get; private set; }
    public int CountGroup { get; private set; }
    public bool IsSpecial { get; private set; }
    public bool IsHostile => Models == BoxModelSet.MiniBoss || Models == BoxModelSet.Boss;

    public static readonly BoxKind Normal = new BoxKind { Models = BoxModelSet.Normal };

    private static readonly Dictionary<string, BoxKind> Known = new Dictionary<string, BoxKind>();

    static BoxKind()
    {
        Add(new BoxKind { Id = "debuff", Title = "MINI BOSS", TitleColor = new Color(0.78f, 0.45f, 1f), Models = BoxModelSet.MiniBoss, CountGroup = 1 });
        Add(new BoxKind { Id = "boss", Title = "BOSS", TitleColor = new Color(1f, 0.3f, 0.25f), Models = BoxModelSet.Boss, CountGroup = 2 });
        Add(new BoxKind { Id = "special", Title = "SPECIAL", TitleColor = new Color(1f, 0.82f, 0.3f), Faces = 5, Models = BoxModelSet.Special, CountGroup = 3, IsSpecial = true });
        Add(new BoxKind { Id = "super", Title = "SUPER SPECIAL", TitleColor = new Color(1f, 0.45f, 0.75f), Faces = 5, Models = BoxModelSet.Super, CountGroup = 4, IsSpecial = true });
        Add(new BoxKind { Id = "used_special", Faces = 5, Models = BoxModelSet.Special, CountGroup = 3 });
        Add(new BoxKind { Id = "used_super", Faces = 5, Models = BoxModelSet.Super, CountGroup = 4 });
        Add(new BoxKind { Id = "used_imposter", Faces = 5, Models = BoxModelSet.Imposter, CountGroup = 3 });
    }

    private static void Add(BoxKind kind) => Known[kind.Id] = kind;

    public static BoxKind Of(string id) => id != null && Known.TryGetValue(id, out var kind) ? kind : Normal;
}
