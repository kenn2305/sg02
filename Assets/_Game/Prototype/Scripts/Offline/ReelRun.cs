using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Random = UnityEngine.Random;

public class ReelRun
{
    private readonly HashSet<long> done = new HashSet<long>();
    private readonly Dictionary<long, string> kinds = new Dictionary<long, string>();
    private int bagLeft, bagHits;

    public List<string> Cards { get; } = new List<string>();
    public List<string> Offers { get; } = new List<string>();      // "" = already bought

    public long Level { get; private set; } = 1;
    public long ReelCount { get; private set; } = 2;
    public int Target { get; private set; } = Random.Range(0, 8);
    public int Hp { get; private set; } = ReelRules.HpMax;
    public int Tokens { get; private set; }
    public int Gold { get; private set; }
    public int ShopRerolls { get; private set; }
    public int ShopPrice => ReelRules.ShopRerollPrice(ShopRerolls);
    public int Poison { get; private set; }
    public int Rain { get; private set; }
    public int Haunted { get; private set; }
    public int Imposter { get; private set; }
    public int Betrayer { get; private set; }
    public long LastMiss { get; private set; } = -1;
    public long BounceReel { get; private set; } = -1;
    public long SpecialReel { get; private set; } = -1;
    public bool SpecialSuper { get; private set; }
    public bool SpecialImposter { get; private set; }
    public JArray Events { get; private set; } = new JArray();

    public IReadOnlyCollection<long> Done => done;
    public IDictionary<long, string> Kinds => kinds;
    public bool IsDone(long reel) => done.Contains(reel);

    public long NextReel()
    {
        long next = 0;
        while (done.Contains(next)) next++;
        return next;
    }

    public void BeginTurn() => Events = new JArray();

    public void BeginLevel(long level, long reelCount)
    {
        Level = level;
        ReelCount = reelCount;
        Target = (Target + Random.Range(1, 8)) % 8;
        ShopRerolls = 0;
        RollOffers();
        done.Clear();
        ClearMiss();
        StopBounce();
    }

    public void Restart()
    {
        Hp = ReelRules.HpMax;
        Tokens = Gold = Poison = Rain = Haunted = Imposter = Betrayer = ShopRerolls = 0;
        Cards.Clear();
        ClearSpecial();
    }

    public void SetHp(int value) => Hp = value;
    public void SetTokens(int value) => Tokens = value;
    public void SetGold(int value) => Gold = value;
    public void BuyShopReroll() { ChangeGold(-ShopPrice, "shop_reroll"); ShopRerolls++; }

    public void RollOffers()
    {
        Offers.Clear();
        for (int i = 0; i < CardCatalog.ShopCards; i++)
        {
            var pool = Random.value < CardCatalog.RareShare ? CardCatalog.Rare : CardCatalog.Common;
            Offers.Add(pool[Random.Range(0, pool.Length)]);
        }
    }

    // Each card action returns why it was refused, or null
    public string BuyCard(int offer)
    {
        if (offer < 0 || offer >= Offers.Count || Offers[offer] == "") return "No card there";
        if (Cards.Count >= CardCatalog.Slots) return "No free card slot";
        int price = CardCatalog.Price(Offers[offer]);
        if (Gold - price < CardCatalog.RerollGoldFloor) return "Not enough gold";
        ChangeGold(-price, "card_buy");
        Cards.Add(Offers[offer]);
        Offers[offer] = "";
        return null;
    }

    public string SellCard(int card)
    {
        if (card < 0 || card >= Cards.Count) return "No card there";
        ChangeGold(CardCatalog.SellValue(Cards[card]), "card_sell");
        Cards.RemoveAt(card);
        return null;
    }

    public string MoveCard(int from, int to)
    {
        if (from < 0 || from >= Cards.Count || to < 0 || to >= Cards.Count) return "No card there";
        string card = Cards[from];
        Cards.RemoveAt(from);
        Cards.Insert(to, card);
        return null;
    }

    public void CursePoison(int turns) => Poison = turns;
    public void CurseHaunted(int turns) => Haunted = turns;
    public void CurseImposter(int turns) => Imposter = turns;
    public void CurseBetrayer(int turns) => Betrayer = turns;
    public void StartRain(int turns) => Rain = turns;
    public void Revive(long reel) => done.Remove(reel);

    public JObject Betray()
    {
        if (Betrayer <= 0) return null;
        Betrayer--;
        int hp = ChangeHp(-(int)Math.Ceiling(ReelRules.HpMax * ReelRules.BetrayerDamage), "betrayer");
        return new JObject { ["hp"] = hp, ["tokens"] = -LoseTokens(ReelRules.BetrayerTokens, "betrayer") };
    }

    public void SpendPoisonTurn()
    {
        if (Poison > 0) Poison--;
    }

    public void SpendHauntedTurn()
    {
        if (Haunted > 0) Haunted--;
    }

    public bool SpendImposterTurn()
    {
        if (Imposter <= 0) return false;
        Imposter--;
        return true;
    }

    public bool SpendRainTurn()
    {
        if (Rain <= 0) return false;
        Rain--;
        return true;
    }

    public void Miss(long reel) => LastMiss = reel;
    public void ClearMiss() => LastMiss = -1;
    public void Bounce(long reel) => BounceReel = reel;
    public void StopBounce() => BounceReel = -1;

    public void PlaceSpecial(long reel, bool super, bool imposter)
    {
        SpecialReel = reel;
        SpecialSuper = super;
        SpecialImposter = imposter;
    }

    public void ClearSpecial() => SpecialReel = -1;

    public void Solve(long reel)
    {
        done.Add(reel);
        ClearMiss();
        StopBounce();
    }

    public void MarkDone(long reel)
    {
        if (done.Add(reel) && LastMiss == reel) ClearMiss();
        if (BounceReel == reel) StopBounce();
    }

    public int ChangeHp(int amount, string source)
    {
        if (amount < 0 && Poison > 0) amount = -((-amount * (100 + ReelRules.PoisonHurt) + 99) / 100);
        Hp += amount;
        Record("hp", amount, source);
        return amount;
    }

    public int Heal(int most, string source)
    {
        if (Poison > 0) most = most * (100 - ReelRules.PoisonHealCut) / 100;
        int healed = Math.Min(ReelRules.HpMax, Hp + most) - Hp;
        ChangeHp(healed, source);
        return healed;
    }

    public void ChangeGold(int amount, string source)
    {
        Gold += amount;
        Record("gold", amount, source);
    }

    public void LoseGoldShare(double share, string source, out int taken)
    {
        taken = Gold > 0 ? (int)Math.Floor(Gold * share) : 0;
        ChangeGold(-taken, source);
    }

    public void AddTokens(int count, string source)
    {
        int used = Math.Min(ReelRules.TokenCap - Tokens, count);
        Tokens += used;
        Record("tokens", used, source);
        ChangeGold((count - used) * ReelRules.GoldSurplus, "surplus");
    }

    public int LoseTokens(int count, string source)
    {
        int lost = Math.Min(count, Tokens);
        Tokens -= lost;
        Record("tokens", -lost, source);
        return lost;
    }

    public void SpendTokens(string source)
    {
        Record("tokens", -Tokens, source);
        Tokens = 0;
    }

    public void Record(string type, int amount, string source)
    {
        if (amount != 0) Events.Add(new JObject { ["type"] = type, ["amount"] = amount, ["source"] = source });
    }

    public void RecordBox(string type, long box, string kind, string source) =>
        Events.Add(new JObject { ["type"] = type, ["box"] = box, ["kind"] = kind, ["source"] = source });

    public int Cleanse(int turns)
    {
        int cut = Math.Min(turns, Poison);
        Poison -= cut;
        int more = Math.Min(turns - cut, Haunted);
        Haunted -= more;
        int last = Math.Min(turns - cut - more, Imposter);
        Imposter -= last;
        int rest = Math.Min(turns - cut - more - last, Betrayer);
        Betrayer -= rest;
        int cleared = cut + more + last + rest;
        Record("cleanse", cleared, "cleanse");
        return cleared;
    }

    public bool DrawHit()
    {
        if (bagLeft <= 0) { bagLeft = ReelRules.Bag; bagHits = ReelRules.BagHits; }
        bool win = Random.Range(0, bagLeft) < bagHits;
        bagLeft--;
        if (win) bagHits--;
        return win;
    }
}
