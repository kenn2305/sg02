using System;

public class PlayGate
{
    private readonly Func<bool> blocked;
    private readonly PresentationQueue queue;
    private readonly IRunInfo run;

    public PlayGate(Func<bool> blocked, PresentationQueue queue, IRunInfo run)
    {
        this.blocked = blocked;
        this.queue = queue;
        this.run = run;
    }

    public bool Blocked => blocked();
    public bool Idle => !Blocked && !queue.Busy && !run.Waiting;
}

public class PendingBox
{
    private long box = -1;

    public void Remember(long value) => box = value;

    public long Take()
    {
        long taken = box;
        box = -1;
        return taken;
    }
}

public class PlayContext
{
    public PlayContext(PlayGate gate, IReelRequests requests, LevelBoxes boxes, CarouselCursor cursor, PendingBox pending)
    {
        Gate = gate;
        Requests = requests;
        Boxes = boxes;
        Cursor = cursor;
        Pending = pending;
    }

    public PlayGate Gate { get; }
    public IReelRequests Requests { get; }
    public LevelBoxes Boxes { get; }
    public CarouselCursor Cursor { get; }
    public PendingBox Pending { get; }

    public RunState State => Requests.State;
    public long View => Cursor.View;
    public ReelState ViewedReel => Boxes.Get(View);
    public bool OnSpecial => Boxes.KindOf(View).IsSpecial;
    public bool CanAct => Gate.Idle && State.Hp > 0;
}
