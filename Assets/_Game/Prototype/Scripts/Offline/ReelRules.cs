public static class ReelRules
{
    public const int HpMax = 100, MissDamage = 5, ClearHeal = 20, SkipHeal = 50, TokenCap = 8, Bag = 4, BagHits = 1;
    public const double TokenOnHit = 0.20, TokenOnMiss = 0.15, BounceChance = 0.15;
    public const long MaxLevel = 4503599627370495;

    public const int DebuffFrom = 3, SpawnReach = 3, FreeTokens = 1;
    public const int BossEvery = 5, BossLateFrom = 15, BossEveryLate = 4;
    public const double HostileShare = 0.40, HostileGrowth = 0.015, HostileShareMax = 0.60;
    public const double DebuffSpawn = 0.25, DebuffGrowth = 0.015, DebuffSpawnMax = 0.40, BossSpawn = 0.10, HostileMax = 0.70;
    public const double SpecialChance = 0.30, SuperChance = 0.20;

    public const int GoldFloor = 0;
    // Shop reroll price (card-system.md): 2,2,3,3,4,4,5,5,6,6 then +1 every 4 rerolls; resets every level.
    public static int ShopRerollPrice(int rerolls) => rerolls < 10 ? 2 + rerolls / 2 : 6 + (rerolls - 8) / 4;

    public const int GoldRoll = 20, GoldPack = 15, GoldSkip = 10, GoldSurplus = 5, GoldDebuff = 5, GoldBoss = 20;
    public const int HealSmall = 25, TokenBonus = 2, RainTurns = 10;
    public const double SkipTokenChance = 0.25, CompleteShare = 0.10, CompleteShareSuper = 0.20;
    public static readonly int[] RewardWeights = { 35, 25, 20, 15, 5 }, RewardWeightsSuper = { 30, 30, 25, 10, 5 };

    public const double WinChance = 0.15, BossWinChance = 0.05, WinHeal = 0.10;
    public const int WinGold = 5, WinTokens = 3;

    public const int SwordDamage = 20, PoisonTurns = 10, CleanseBounce = 1, CleanseSuper = 3, HauntedTurns = 10, ImposterTurns = 20;
    public const double ThiefShare = 0.35, SkullShare = 0.10, ZombieShare = 0.10, BossDamage = 0.30;
    public const double ZombieDebuff = 0.20, ZombieBoss = 0.15, BetrayerDamage = 0.10;
    public const int BetrayerTurns = 10, BetrayerTokens = 2;
    public const double PoisonShare = 0.02, HauntDebuff = 0.30, HauntBoss = 0.10;
    public const int PoisonHurt = 20, PoisonHealCut = 10, ThiefTokens = 1, LockTokens = 3, CollectorTokens = 4;
    public const double ImposterChance = 0.50, ImposterGold = 0.20, ImposterDamage = 0.30;
}
