public static class ReelRules
{
    public const int HpMax = 100, MissDamage = 5, ClearHeal = 20, SkipHeal = 50, TokenCap = 8, Bag = 8, BagHits = 2;
    public const double TokenOnMiss = 0.25, BounceChance = 0.20;
    public const long MaxLevel = 4503599627370495;

    public const int DebuffFrom = 3, BossEvery = 5, BossLateFrom = 15, BossEveryLate = 4, SpecialReach = 2;
    public const double HostileShare = 0.40, HostileGrowth = 0.015, HostileShareMax = 0.60, HostileMax = 0.70;
    public const double SpecialChance = 0.20, SuperChance = 0.15, SpecialOnDebuff = 0.10;

    public const int GoldRoll = 20, GoldPack = 15, GoldSkip = 10, GoldSurplus = 5, GoldDebuff = 5, GoldBoss = 20;
    public const int HealSmall = 25, TokenBonus = 2, RainTurns = 10;
    public const double SkipTokenChance = 0.25, CompleteShare = 0.10, CompleteShareSuper = 0.20;
    public static readonly int[] RewardWeights = { 35, 25, 20, 15, 5 }, RewardWeightsSuper = { 30, 30, 25, 10, 5 };

    public const double WinChance = 0.15, WinHeal = 0.10;
    public const int WinGold = 5, WinTokens = 3;

    public const int SwordDamage = 20, PoisonTurns = 10, CleanseBounce = 1, CleanseSuper = 3, HauntedTurns = 10, ImposterTurns = 20;
    public const double ThiefShare = 0.35, SkullShare = 0.02, ZombieShare = 0.10, BossDamage = 0.30;
    public const double PoisonShare = 0.02, HauntDebuff = 0.30, HauntBoss = 0.10;
    public const int PoisonHurt = 20, PoisonHealCut = 10, ThiefTokens = 1, LockTokens = 3, CollectorTokens = 4;
    public const double ImposterChance = 0.50, ImposterGold = 0.20, ImposterDamage = 0.30;
}
