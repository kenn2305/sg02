using Newtonsoft.Json.Linq;

public class GodSwitches
{
    public bool Hit { get; private set; }
    public bool Bounce { get; private set; }
    public bool Health { get; private set; }
    public bool Tokens { get; private set; }
    public float SpecialRate { get; private set; } = 0.2f;
    public float SuperChance { get; private set; } = 0.05f;

    public void Apply(JObject god)
    {
        Hit = (bool?)god["hit"] ?? false;
        Bounce = (bool?)god["bounce"] ?? false;
        Health = (bool?)god["health"] ?? false;
        Tokens = (bool?)god["tokens"] ?? false;
        SpecialRate = (float?)god["special_rate"] ?? SpecialRate;
        SuperChance = (float?)god["super_chance"] ?? SuperChance;
    }
}

public class RunState
{
    public long Level { get; private set; }
    public long ReelCount { get; private set; }
    public int Target { get; private set; }
    public JObject Done { get; private set; }
    public JObject Kinds { get; private set; }
    public int Hp { get; private set; }
    public int HpMax { get; private set; } = 100;
    public int Tokens { get; private set; }
    public int TokenCap { get; private set; } = 8;
    public int Gold { get; private set; }
    public int ShopPrice { get; private set; } = 2;
    public long BounceReel { get; private set; } = -1;
    public int Poison { get; private set; }
    public int Rain { get; private set; }
    public int Haunted { get; private set; }
    public int Imposter { get; private set; }
    public int Betrayer { get; private set; }
    public long LastMiss { get; private set; } = -1;
    public bool DebugAllowed { get; private set; }
    public GodSwitches God { get; } = new GodSwitches();

    public bool TokenBarFull => Tokens >= TokenCap;

    public void Apply(JObject o)
    {
        if (o["level"] != null) Level = (long)o["level"];
        if (o["reel_count"] != null) ReelCount = (long)o["reel_count"];
        if (o["target"] != null) Target = (int)o["target"];
        if (o["hp"] != null) Hp = (int)o["hp"];
        if (o["hp_max"] != null) HpMax = (int)o["hp_max"];
        if (o["tokens"] != null) Tokens = (int)o["tokens"];
        if (o["token_cap"] != null) TokenCap = (int)o["token_cap"];
        if (o["gold"] != null) Gold = (int)o["gold"];
        if (o["shop_price"] != null) ShopPrice = (int)o["shop_price"];
        if (o["bounce_reel"] != null) BounceReel = (long)o["bounce_reel"];
        if (o["poison"] != null) Poison = (int)o["poison"];
        if (o["rain"] != null) Rain = (int)o["rain"];
        if (o["haunted"] != null) Haunted = (int)o["haunted"];
        if (o["imposter"] != null) Imposter = (int)o["imposter"];
        if (o["betrayer"] != null) Betrayer = (int)o["betrayer"];
        if (o["done"] is JObject done) Done = done;
        if (o["kinds"] != null) Kinds = o["kinds"] as JObject;
        if (o["debug"] != null) DebugAllowed = (bool)o["debug"];
        if (o["god"] is JObject god) God.Apply(god);
        LastMiss = o["last_miss"] != null && o["last_miss"].Type != JTokenType.Null ? (long)o["last_miss"] : -1;
    }
}
