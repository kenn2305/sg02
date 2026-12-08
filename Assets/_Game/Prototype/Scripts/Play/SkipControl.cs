public class SkipControl
{
    private readonly PlayContext context;
    private readonly ToyHud hud;

    public SkipControl(PlayContext context, ToyHud hud)
    {
        this.context = context;
        this.hud = hud;
    }

    private bool CanUseTokens
    {
        get
        {
            if (!context.Gate.Idle || !context.State.TokenBarFull) return false;
            var boxes = context.Boxes;
            long frontier = boxes.Frontier;
            return context.State.Hp <= 0
                || (context.State.LastMiss >= 0 && context.State.LastMiss == frontier)
                || (boxes.KindId(frontier) == "debuff" && boxes.Get(frontier).Mode == ReelMode.Spin);
        }
    }

    private bool CanSkipSpecial => context.CanAct && context.OnSpecial;

    public bool Available => CanUseTokens || CanSkipSpecial;

    public void Press()
    {
        if (context.OnSpecial && context.State.Hp > 0)
        {
            long view = context.View;
            if (CanSkipSpecial && context.Requests.SkipSpecial(view)) context.Pending.Remember(view);
            else hud.Deny();
        }
        else if (CanUseTokens) UseTokens();
        else hud.Deny();
    }

    public void UseTokens()
    {
        if (!CanUseTokens || !context.Requests.SkipWithTokens(context.Boxes.Frontier)) return;
        context.Cursor.MoveTo(context.Boxes.Frontier);
    }
}
