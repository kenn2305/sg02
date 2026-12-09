using System.Collections.Generic;

public static class Looks
{
    public static readonly EffectLook Plain = new PlainLook();
    public static readonly EffectLook Betrayed = new BetrayedLook();

    private static readonly Dictionary<string, EffectLook> Known = new Dictionary<string, EffectLook>
    {
        ["win"] = new JackpotLook(),
        ["sword"] = new SwordLook(),
        ["coin_thief"] = new CoinThiefLook(),
        ["card_lock"] = new CardLockLook(),
        ["skull"] = new SkullLook(),
        ["poison"] = new PoisonLook(),
        ["red_sword"] = new RedSwordLook(),
        ["card_collector"] = new CardCollectorLook(),
        ["haunted"] = new HauntedLook(),
        ["zombie"] = new ZombieLook(),
        ["imposter"] = new ImposterLook(),
        ["betrayer"] = new BetrayerLook(),
        ["gold"] = new GoldLook(),
        ["pack"] = new PackLook(),
        ["heal"] = new HealLook(),
        ["tokens"] = new TokensLook(),
        ["complete"] = new CompleteLook(),
        ["rain"] = new RainLook(),
    };

    public static EffectLook Of(string id) => id != null && Known.TryGetValue(id, out var look) ? look : Plain;
}
