using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using SaiGame.Services;
using UnityEngine;

public class ReelServerClient : MonoBehaviour
{
    [Tooltip("Lua script that starts or resumes a session")]
    [SerializeField] string startScripts = "reel_start";
    [Tooltip("Lua script that checks one stop")]
    [SerializeField] string stopScript = "reel_stop";
    [Tooltip("Lua script that jumps to a level (testing only)")]
    [SerializeField] string setLevelScript = "reel_set_level";
    [Tooltip("Lua script that rerolls a missed reel or spends the token bar on it")]
    [SerializeField] string actionScript = "reel_action";
    [Tooltip("Lua script behind God mode (testing only)")]
    [SerializeField] string debugScript = "reel_debug";
    [Tooltip("Print server responses to the Console")]
    [SerializeField] bool logResponses = true;

    [Header("Offline prototype")]
    [Tooltip("Editor and development builds only: when nobody is logged in, use a local fake server so the Prototype scene can be played directly")]
    [SerializeField] bool offlineWithoutLogin = true;

    public bool Offline => local != null;
    // God mode: allowed while the server says so, and the switches it currently holds
    public bool DebugAllowed { get; private set; }
    public bool GodHit { get; private set; }
    public bool GodBounce { get; private set; }
    public bool GodHealth { get; private set; }
    public bool GodTokens { get; private set; }
    public float GodSpecialRate { get; private set; } = 0.2f;
    public float GodSuperChance { get; private set; } = 0.05f;
    LocalReelServer local;
    static bool LoggedIn => SaiServer.Instance != null && SaiServer.Instance.IsAuthenticated;

    public string SessionId { get; private set; }
    public long Level { get; private set; }
    public long ReelCount { get; private set; }
    public int Target { get; private set; }
    public JObject Done { get; private set; }
    // box kinds from the server: box number (from 0) -> "special", "super", "debuff", "boss", or "used_special" / "used_super" / "used_imposter" after one was rolled; missing means a normal box
    public JObject Kinds { get; private set; }
    public string KindOf(long reel) => (string)Kinds?[reel.ToString()];
    public bool Ready { get; private set; }
    public bool Waiting { get; private set; }

    // run state kept on the server (see reel_config)
    public int Hp { get; private set; }
    public int HpMax { get; private set; } = 100;
    public int Tokens { get; private set; }
    public int TokenCap { get; private set; } = 8;
    public bool TokenBarFull => Tokens >= TokenCap;
    public int Gold { get; private set; }
    // the box in play that bounces (its roll always hits), -1 if none
    public long BounceReel { get; private set; } = -1;
    // effects still running: stops left of Poison and of the Super Special token rain, and of Haunted Box
    public int Poison { get; private set; }
    public int Rain { get; private set; }
    public int Haunted { get; private set; }
    public int Imposter { get; private set; }
    // the box the server counts as missed and not yet rerolled, -1 if none
    public long LastMiss { get; private set; } = -1;

    public event Action OnStarted;
    public event Action<JObject> OnStopResult;
    public event Action<JObject> OnActionResult;
    public event Action<JObject> OnDebugResult;
    // a stop or action did not go through: what is on screen may no longer match the server
    public event Action OnFailed;

    void Fail(string _)
    {
        Waiting = false;
        OnFailed?.Invoke();
    }

    void Start()
    {
        if (!LoggedIn)
        {
            if (!offlineWithoutLogin || !(Application.isEditor || Debug.isDebugBuild))
            {
                Debug.LogError("Not logged in: run the game from the Login scene");
                return;
            }
            local = new LocalReelServer();
            Debug.Log("[reel] Offline prototype mode: nothing is sent to the server");
            StartLevel();
            return;
        }

        // the server expires a session after 30 minutes: look up the last one so reel_start can carry its run on
        Waiting = true;
        SaiServer.Instance.BattleSessions.GetSessions(1, 0, r =>
        {
            // a run that was ended on purpose is not picked up again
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

    void StartLevel()
    {
        Waiting = true;
        var p = new JObject();
        if (SessionId != null) p["session_id"] = SessionId;
        Run(startScripts, p, o =>
        {
            Waiting = false;
            SessionId = (string)o["session_id"];
            Apply(o);
            Ready = true;
            OnStarted?.Invoke();
        }, _ => Waiting = false);
    }

    public bool StopReel(long reel)
    {
        if (!Ready || Waiting) return false;
        Waiting = true;
        var p = new JObject { ["session_id"] = SessionId, ["reel"] = reel };

        Run(stopScript, p, o =>
        {
            Waiting = false;
            Apply(o);
            OnStopResult?.Invoke(o);
        }, Fail);

        return true;
    }

    public bool SetLevel(long level)
    {
        if (!Ready || Waiting || level < 1) return false;
        Waiting = true;
        var p = new JObject { ["session_id"] = SessionId, ["level"] = level };

        Run(setLevelScript, p, o =>
        {
            Waiting = false;
            Apply(o);
            OnStarted?.Invoke();
        }, _ => Waiting = false);

        return true;
    }

    public bool Reroll(long reel) => SendAction(reel, "reroll");
    public bool SkipWithTokens(long reel) => SendAction(reel, "skip");
    public bool RollSpecial(long reel) => SendAction(reel, "special_roll");
    public bool SkipSpecial(long reel) => SendAction(reel, "special_skip");

    bool SendAction(long reel, string action)
    {
        if (!Ready || Waiting) return false;
        Waiting = true;
        var p = new JObject { ["session_id"] = SessionId, ["reel"] = reel, ["action"] = action };
        Run(actionScript, p, o =>
        {
            Waiting = false;
            Apply(o);
            OnActionResult?.Invoke(o);
        }, Fail);
        return true;
    }

    // changes: any of always_hit, always_bounce, endless_health, endless_tokens, hp, tokens, gold
    public bool SendDebug(JObject changes)
    {
        if (!Ready || Waiting || !DebugAllowed) return false;
        Waiting = true;
        changes["session_id"] = SessionId;
        Run(debugScript, changes, o =>
        {
            Waiting = false;
            Apply(o);
            OnDebugResult?.Invoke(o);
        }, _ => Waiting = false);
        return true;
    }

    JObject RunLocal(string script, JObject p)
    {
        if (script == debugScript) return local.Debug(p);
        if (script == actionScript) return local.Action((long)p["reel"], (string)p["action"]);
        if (script == stopScript) return local.Stop((long)p["reel"]);
        if (script == setLevelScript) return local.SetLevel((long)p["level"]);
        return local.Start();
    }

    // answers a moment later, like the real server
    IEnumerator Answer(string script, JObject payload, Action<JObject> ok, Action<string> fail)
    {
        yield return new WaitForSecondsRealtime(0.15f);
        var output = RunLocal(script, payload);
        if (logResponses) Debug.Log($"[offline {script}] {output.ToString(Newtonsoft.Json.Formatting.None)}");
        if (output["error"] != null) fail?.Invoke((string)output["error"]);
        else ok(output);
    }

    void Apply(JObject o)
    {
        if (o["level"] != null) Level = (long)o["level"];
        if (o["reel_count"] != null) ReelCount = (long)o["reel_count"];
        if (o["target"] != null) Target = (int)o["target"];
        if (o["hp"] != null) Hp = (int)o["hp"];
        if (o["hp_max"] != null) HpMax = (int)o["hp_max"];
        if (o["tokens"] != null) Tokens = (int)o["tokens"];
        if (o["token_cap"] != null) TokenCap = (int)o["token_cap"];
        if (o["gold"] != null) Gold = (int)o["gold"];
        if (o["bounce_reel"] != null) BounceReel = (long)o["bounce_reel"];
        if (o["poison"] != null) Poison = (int)o["poison"];
        if (o["rain"] != null) Rain = (int)o["rain"];
        if (o["haunted"] != null) Haunted = (int)o["haunted"];
        if (o["imposter"] != null) Imposter = (int)o["imposter"];
        if (o["done"] is JObject done) Done = done;
        if (o["kinds"] != null) Kinds = o["kinds"] as JObject;
        if (o["debug"] != null) DebugAllowed = (bool)o["debug"];
        if (o["god"] is JObject god)
        {
            GodHit = (bool?)god["hit"] ?? false;
            GodBounce = (bool?)god["bounce"] ?? false;
            GodHealth = (bool?)god["health"] ?? false;
            GodTokens = (bool?)god["tokens"] ?? false;
            GodSpecialRate = (float?)god["special_rate"] ?? GodSpecialRate;
            GodSuperChance = (float?)god["super_chance"] ?? GodSuperChance;
        }
        LastMiss = o["last_miss"] != null && o["last_miss"].Type != JTokenType.Null ? (long)o["last_miss"] : -1;
    }

    void Run(string script, JObject payload, Action<JObject> ok, Action<string> fail = null)
    {
        if (local != null)
        {
            StartCoroutine(Answer(script, payload, ok, fail));
            return;
        }

        if (!LoggedIn)
        {
            Debug.LogError($"[{script}] Not logged in");
            fail?.Invoke("Not logged in");
            return;
        }

        string body = new JObject { ["payload"] = payload }.ToString();
        SaiServer.Instance.BattleScript.RunScript(script, body, json =>
        {
            if (logResponses && Debug.isDebugBuild) Debug.Log($"[{script}] {json}");
            var root = JObject.Parse(json);
            var output = (root["output"] as JObject) ?? root;

            if (output["error"] != null)
            {
                Debug.LogWarning($"[{script}] {output["error"]}");
                fail?.Invoke((string)output["error"]);
                return;
            }
            ok(output);
        }, err => { Debug.LogError($"[{script}] {err}"); fail?.Invoke(err); });
    }
}