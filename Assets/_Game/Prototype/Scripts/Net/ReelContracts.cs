using Newtonsoft.Json.Linq;

public interface IRunInfo
{
    RunState State { get; }
    bool Waiting { get; }
}

public interface IReelRequests : IRunInfo
{
    bool StopReel(long reel);
    bool Reroll(long reel);
    bool SkipWithTokens(long reel);
    bool RollSpecial(long reel);
    bool SkipSpecial(long reel);
}

public interface ILevelRequests : IRunInfo
{
    bool Ready { get; }
    bool ContinueToNextLevel();
    bool ShopReroll();
    bool BuyCard(int offer);
    bool SellCard(int card);
    bool MoveCard(int from, int to);
}

public interface IReelDebug : IRunInfo
{
    bool Offline { get; }
    bool SetLevel(long level);
    bool SendDebug(JObject changes);
}
