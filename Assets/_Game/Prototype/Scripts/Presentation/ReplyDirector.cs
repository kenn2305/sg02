using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public class ReplyDirector
{
    private readonly IReplyPresenter stop, aftermath;
    private readonly Dictionary<string, IReplyPresenter> actions;
    private readonly RunState state;

    public ReplyDirector(IReplyPresenter stop, Dictionary<string, IReplyPresenter> actions, IReplyPresenter aftermath, RunState state)
    {
        this.state = state;
        this.stop = stop;
        this.actions = actions;
        this.aftermath = aftermath;
    }

    public static ReplyDirector For(Stage stage, PresentationQueue queue, RunState state, System.Action<bool> leave) =>
        new ReplyDirector(
            new StopPresenter(stage, queue),
            new Dictionary<string, IReplyPresenter>
            {
                ["reroll"] = new RerollPresenter(stage, queue),
                ["skip"] = new TokenSkipPresenter(stage, queue),
                ["special_roll"] = new SpecialRollPresenter(stage, queue),
                ["special_skip"] = new SpecialSkipPresenter(stage, queue),
            },
            new AftermathPresenter(stage, queue, leave),
            state);

    public void Stop(JObject reply, long box)
    {
        var changes = Changes(reply);
        stop.Present(reply, box, changes);
        aftermath.Present(reply, box, changes);
    }

    public void Action(JObject reply, long box)
    {
        var changes = Changes(reply);
        if (actions.TryGetValue((string)reply["action"], out var presenter)) presenter.Present(reply, box, changes);
        aftermath.Present(reply, box, changes);
    }

    private ReplyChanges Changes(JObject reply) => new ReplyChanges(reply["events"] as JArray, state);
}
