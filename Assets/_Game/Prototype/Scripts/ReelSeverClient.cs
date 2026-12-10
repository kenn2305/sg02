using System;
using Newtonsoft.Json.Linq;
using SaiGame.Services;
using UnityEngine;

public class ReelServerClient : MonoBehaviour, IReelRequests, ILevelRequests, IReelDebug
{
    [Tooltip("Lua script that starts or resumes a session")]
    [SerializeField] private string startScripts = "reel_start";
    [Tooltip("Lua script that checks one stop")]
    [SerializeField] private string stopScript = "reel_stop";
    [Tooltip("Lua script that jumps to a level (testing only)")]
    [SerializeField] private string setLevelScript = "reel_set_level";
    [Tooltip("Lua script that rerolls a missed reel or spends the token bar on it")]
    [SerializeField] private string actionScript = "reel_action";
    [Tooltip("Lua script behind God mode (testing only)")]
    [SerializeField] private string debugScript = "reel_debug";
    [Tooltip("Print server responses to the Console")]
    [SerializeField] private bool logResponses = true;

    [Header("Offline prototype")]
    [Tooltip("Editor and development builds only: when nobody is logged in, use a local fake server so the Prototype scene can be played directly")]
    [SerializeField] private bool offlineWithoutLogin = true;

    private IReelTransport transport;

    public RunState State { get; } = new RunState();
    public bool Offline => transport is OfflineTransport;
    public string SessionId { get; private set; }
    public bool Ready { get; private set; }
    public bool Waiting { get; private set; }

    public event Action OnStarted;
    public event Action<JObject> OnStopResult;
    public event Action<JObject> OnActionResult;
    public event Action<JObject> OnDebugResult;
    public event Action OnFailed;

    private void Start()
    {
        if (ServerTransport.LoggedIn)
        {
            transport = new ServerTransport(logResponses);
            ResumeLastRun();
            return;
        }
        if (!offlineWithoutLogin || !(Application.isEditor || Debug.isDebugBuild))
        {
            Debug.LogError("Not logged in: run the game from the Login scene");
            return;
        }
        transport = new OfflineTransport(this, logResponses, startScripts, stopScript, setLevelScript, actionScript, debugScript);
        Debug.Log("[reel] Offline prototype mode: nothing is sent to the server");
        StartLevel();
    }

    private void ResumeLastRun()
    {
        Waiting = true;
        SaiServer.Instance.BattleSessions.GetSessions(1, 0, r =>
        {
            if (r.sessions != null && r.sessions.Length > 0 && r.sessions[0].status != "ended") SessionId = r.sessions[0].id;
            StartLevel();
        }, err => { Waiting = false; Debug.LogError($"[reel] Cannot look up the last run: {err}"); });
    }

    public bool ContinueToNextLevel()
    {
        if (!Ready || Waiting) return false;
        StartLevel();
        return true;
    }

    private void StartLevel()
    {
        var payload = new JObject();
        if (SessionId != null) payload["session_id"] = SessionId;
        Send(startScripts, payload, o =>
        {
            SessionId = (string)o["session_id"];
            Ready = true;
            OnStarted?.Invoke();
        });
    }

    public bool StopReel(long reel) =>
        Request(stopScript, new JObject { ["reel"] = reel }, o => OnStopResult?.Invoke(o), Fail);

    public bool SetLevel(long level) =>
        level >= 1 && Request(setLevelScript, new JObject { ["level"] = level }, _ => OnStarted?.Invoke());

    public bool ShopReroll() => Request(actionScript, new JObject { ["reel"] = 0, ["action"] = "shop_reroll" }, _ => { });

    public bool BuyCard(int offer) => CardRequest("card_buy", offer, 0);
    public bool SellCard(int card) => CardRequest("card_sell", card, 0);

    public bool MoveCard(int from, int to)
    {
        if (!CardRequest("card_move", from, to)) return false;
        State.MoveCard(from, to);
        return true;
    }

    private bool CardRequest(string action, int card, int to) =>
        Request(actionScript, new JObject { ["reel"] = 0, ["action"] = action, ["card"] = card, ["to"] = to }, _ => { });

    public bool Reroll(long reel) => SendAction(reel, "reroll");
    public bool SkipWithTokens(long reel) => SendAction(reel, "skip");
    public bool RollSpecial(long reel) => SendAction(reel, "special_roll");
    public bool SkipSpecial(long reel) => SendAction(reel, "special_skip");

    public bool SendDebug(JObject changes) =>
        State.DebugAllowed && Request(debugScript, changes, o => OnDebugResult?.Invoke(o));

    private bool SendAction(long reel, string action) =>
        Request(actionScript, new JObject { ["reel"] = reel, ["action"] = action }, o => OnActionResult?.Invoke(o), Fail);

    private bool Request(string script, JObject payload, Action<JObject> ok, Action<string> fail = null)
    {
        if (!Ready || Waiting) return false;
        payload["session_id"] = SessionId;
        Send(script, payload, ok, fail);
        return true;
    }

    private void Send(string script, JObject payload, Action<JObject> ok, Action<string> fail = null)
    {
        Waiting = true;
        transport.Run(script, payload, o =>
        {
            Waiting = false;
            State.Apply(o);
            ok(o);
        }, fail ?? (_ => Waiting = false));
    }

    private void Fail(string _)
    {
        Waiting = false;
        OnFailed?.Invoke();
    }
}
