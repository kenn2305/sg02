using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using SaiGame.Services;
using UnityEngine;

public interface IReelTransport
{
    void Run(string script, JObject payload, Action<JObject> ok, Action<string> fail);
}

public class ServerTransport : IReelTransport
{
    private readonly bool log;

    public ServerTransport(bool log) => this.log = log;

    public static bool LoggedIn => SaiServer.Instance != null && SaiServer.Instance.IsAuthenticated;

    public void Run(string script, JObject payload, Action<JObject> ok, Action<string> fail)
    {
        if (!LoggedIn)
        {
            Debug.LogError($"[{script}] Not logged in");
            fail?.Invoke("Not logged in");
            return;
        }

        string body = new JObject { ["payload"] = payload }.ToString();
        SaiServer.Instance.BattleScript.RunScript(script, body, json =>
        {
            if (log && Debug.isDebugBuild) Debug.Log($"[{script}] {json}");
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

public class OfflineTransport : IReelTransport
{
    private const float Delay = 0.15f;

    private readonly MonoBehaviour host;
    private readonly bool log;
    private readonly Dictionary<string, Func<JObject, JObject>> scripts;

    public OfflineTransport(MonoBehaviour host, bool log, string start, string stop, string setLevel, string action, string debug)
    {
        this.host = host;
        this.log = log;
        var server = new LocalReelServer();
        scripts = new Dictionary<string, Func<JObject, JObject>>
        {
            [start] = _ => server.Start(),
            [stop] = p => server.Stop((long)p["reel"]),
            [setLevel] = p => server.SetLevel((long)p["level"]),
            [action] = p => server.Action((long)p["reel"], (string)p["action"], (int?)p["card"] ?? -1, (int?)p["to"] ?? -1),
            [debug] = p => server.Debug(p),
        };
    }

    public void Run(string script, JObject payload, Action<JObject> ok, Action<string> fail) =>
        host.StartCoroutine(Answer(script, payload, ok, fail));

    private IEnumerator Answer(string script, JObject payload, Action<JObject> ok, Action<string> fail)
    {
        yield return new WaitForSecondsRealtime(Delay);
        var output = scripts[script](payload);
        if (log) Debug.Log($"[offline {script}] {output.ToString(Newtonsoft.Json.Formatting.None)}");
        if (output["error"] != null) fail?.Invoke((string)output["error"]);
        else ok(output);
    }
}
