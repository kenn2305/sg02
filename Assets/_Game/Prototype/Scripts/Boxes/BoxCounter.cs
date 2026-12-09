using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public static class BoxCounter
{
    private static readonly string[] Names = { "NORMAL", "MINI BOSS", "BOSS", "GIFT", "SUPER GIFT" };

    public static string[] Count(long reelCount, JObject kinds, ICollection<long> solved)
    {
        var all = new long[Names.Length];
        var gone = new long[Names.Length];
        all[0] = reelCount;
        if (kinds != null)
            foreach (var p in kinds.Properties())
            {
                all[BoxKind.Of((string)p.Value).CountGroup]++;
                all[0]--;
            }
        foreach (long box in solved) gone[BoxKind.Of((string)kinds?[box.ToString()]).CountGroup]++;
        var lines = new string[Names.Length];
        for (int i = 0; i < Names.Length; i++) lines[i] = $"{Names[i]} {all[i] - gone[i]}/{all[i]}";
        return lines;
    }
}
