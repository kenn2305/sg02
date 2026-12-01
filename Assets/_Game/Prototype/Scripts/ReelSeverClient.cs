using System;
using Newtonsoft.Json.Linq;
using SaiGame.Services;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class ReelServerClient : MonoBehaviour
{
    [Tooltip("Lua script that starts or resumes a session")]
    [SerializeField] string startScripts = "reel_start";
    [Tooltip("Lua script that checks one stop")]
    [SerializeField] string stopScript = "reel_stop";
    [Tooltip("Lua script that jumps to a level (testing only)")]
    [SerializeField] string setLevelScript = "reel_set_level";
    [Tooltip("Print server responses to the Console")]
    [SerializeField] bool logResponses = true;

    public string SessionId { get; private set; }
    public long Level { get; private set; }
    public long ReelCount { get; private set; }
    public int Target { get; private set; }
    public JObject Done { get; private set; }
    public bool Ready { get; private set; }
    public bool Waiting { get; private set; }
    public double Elapsed => Now - timerStart;

    public event Action OnStarted;
    public event Action<JObject> OnStopResult;

    double timerStart;
    static double Now => Time.realtimeSinceStartupAsDouble;
    public static double FromInputTime(double t) => t + (Now - InputState.currentTime);

    void Start()
    {
        if (SaiServer.Instance == null || !SaiServer.Instance.IsAuthenticated)
        {
            Debug.LogError("Not logged in: run the game from the Login scene");
            return;
        }

        StartLevel();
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
        Run(startScripts, new JObject(), o =>
        {
            Waiting = false;
            SessionId = (string)o["session_id"];
            Done = o["done"] as JObject;
            Apply(o);
            timerStart = Now;
            Ready = true;
            OnStarted?.Invoke();
        }, _ => Waiting = false);
    }

    public bool StopReel(long reel, double pressTime)
    {
        if (!Ready || Waiting) return false;
        double elapsed = pressTime - timerStart;
        timerStart = pressTime;
        Waiting = true;
        var p = new JObject
        {
            ["session_id"] = SessionId,
            ["reel"] = reel,
            ["elapsed"] = Math.Round(elapsed, 3),
        };

        Run(stopScript, p, o =>
        {
            Waiting = false;
            Apply(o);
            OnStopResult?.Invoke(o);
        }, _ => Waiting = false);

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
            Done = null;
            Apply(o);
            timerStart = Now;
            OnStarted?.Invoke();
        }, _ => Waiting = false);

        return true;
    }

    void ClearDone() => Done = null;

    void Apply(JObject o)
    {
        if (o["level"] != null) Level = (long)o["level"];
        if (o["reel_count"] != null) ReelCount = (long)o["reel_count"];
        if (o["target"] != null) Target = (int)o["target"];
    }

    void Run(string script, JObject payload, Action<JObject> ok, Action<string> fail = null)
    {
        if (SaiServer.Instance == null || !SaiServer.Instance.IsAuthenticated)
        {
            Debug.LogError($"[{script}] Not logged in");
            fail?.Invoke("Not logged in");
            return;
        }

        string body = new JObject { ["payload"] = payload }.ToString();
        SaiServer.Instance.BattleScript.RunScript(script, body, json =>
        {
            if (logResponses) Debug.Log($"[{script}] {json}");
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