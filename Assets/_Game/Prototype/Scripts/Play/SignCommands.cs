public abstract class SignCommand
{
    protected SignCommand(PlayContext context) => Context = context;

    protected PlayContext Context { get; }

    public abstract bool CanExecute();
    public abstract void Execute();
    public virtual void Refuse() { }
}

public class BrowseCommand : SignCommand
{
    private readonly int direction;

    public BrowseCommand(PlayContext context, int direction) : base(context) => this.direction = direction;

    public override bool CanExecute()
    {
        long target = Context.View + direction;
        return target >= 0 && target < Context.Boxes.Count;
    }

    public override void Execute() => Context.Cursor.Move(direction);
}

public class StopCommand : SignCommand
{
    private readonly TargetBoard board;

    public StopCommand(PlayContext context, TargetBoard board) : base(context) => this.board = board;

    public override bool CanExecute()
    {
        if (!Context.CanAct) return false;
        long view = Context.View;
        return Context.OnSpecial
            || (view == Context.Boxes.Frontier && Context.State.LastMiss != view && Context.ViewedReel.Mode == ReelMode.Spin);
    }

    public override void Execute()
    {
        long view = Context.View;
        var reel = Context.ViewedReel;
        if (Context.OnSpecial)
        {
            if (!Context.Requests.RollSpecial(view)) return;
            reel.StartSpin();
        }
        else if (!Context.Requests.StopReel(view)) return;
        reel.BeginStop();
        Context.Pending.Remember(view);
    }

    public override void Refuse()
    {
        if (!Context.Gate.Blocked && Context.View > Context.Boxes.Frontier) board.ShowHint(Context.Boxes.Frontier + 1);
    }
}

public class RerollCommand : SignCommand
{
    public RerollCommand(PlayContext context) : base(context) { }

    public override bool CanExecute() => Context.CanAct && Context.ViewedReel.Mode == ReelMode.Wrong;

    public override void Execute() => Context.Requests.Reroll(Context.View);
}

public class JumpCommand : SignCommand
{
    private readonly JumpPad pad;

    public JumpCommand(PlayContext context, JumpPad pad) : base(context) => this.pad = pad;

    public override bool CanExecute() => pad != null;

    public override void Execute() => pad.Open(Context.Boxes.Count, Context.Boxes.LastSolved);
}
