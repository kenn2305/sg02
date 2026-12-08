using System.Collections.Generic;

public class PlayerActions
{
    private readonly PlayContext context;
    private readonly SignButton[] signs;
    private readonly Dictionary<SignButton.Action, SignCommand> commands;

    public PlayerActions(PlayContext context, SignButton[] signs, TargetBoard board, JumpPad pad)
    {
        this.context = context;
        this.signs = signs;
        commands = new Dictionary<SignButton.Action, SignCommand>
        {
            [SignButton.Action.Prev] = new BrowseCommand(context, -1),
            [SignButton.Action.Next] = new BrowseCommand(context, 1),
            [SignButton.Action.Stop] = new StopCommand(context, board),
            [SignButton.Action.Reroll] = new RerollCommand(context),
            [SignButton.Action.Jump] = new JumpCommand(context, pad),
        };
    }

    public bool CanUse(SignButton.Action action) =>
        !context.Gate.Blocked && context.Boxes.Count > 0 && commands[action].CanExecute();

    public void Activate(SignButton.Action action)
    {
        bool allowed = CanUse(action);
        Animate(action, allowed);
        if (allowed) commands[action].Execute();
        else commands[action].Refuse();
    }

    public void Tap()
    {
        if (context.Gate.Blocked || context.Boxes.Count <= 0) return;
        Activate(context.ViewedReel.Mode == ReelMode.Wrong ? SignButton.Action.Reroll : SignButton.Action.Stop);
    }

    private void Animate(SignButton.Action action, bool allowed)
    {
        if (signs == null) return;
        foreach (var sign in signs)
        {
            if (sign == null || sign.Kind != action) continue;
            if (allowed) sign.Press();
            else sign.Deny();
        }
    }
}
