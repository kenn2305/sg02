using UnityEngine;

public class LoadingScreen
{
    private readonly ILevelRequests client;
    private readonly Color background;
    private readonly float minTime;
    private bool waiting = true;
    private float until;

    public LoadingScreen(ILevelRequests client, Color background, float minTime)
    {
        this.client = client;
        this.background = background;
        this.minTime = minTime;
    }

    public bool Active => waiting || Time.unscaledTime < until;

    public void Begin()
    {
        waiting = true;
        until = Time.unscaledTime + minTime;
    }

    public void Done()
    {
        waiting = false;
        until = Mathf.Max(until, Time.unscaledTime);
    }

    public void Draw()
    {
        var old = GUI.color;
        GUI.color = background;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        float unit = ScreenUnit.Value;
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f, wide = Screen.width * 0.9f;
        var gold = new Color(1f, 0.82f, 0.3f);
        string title = client.Ready && client.State.Level > 0 ? "LOADING LEVEL " + client.State.Level : "LOADING";
        ToyFont.Draw(title, new Vector2(cx, cy - 50f * unit), 60f * unit, gold, wide);

        if (!waiting || client.Waiting)
        {
            string dots = new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
            ToyFont.Draw("BUILDING REELS" + dots, new Vector2(cx, cy + 20f * unit), 30f * unit, Color.white, wide);
            return;
        }

        string message = client.Ready ? "COULD NOT REACH THE SERVER" : "NOT LOGGED IN: START FROM THE LOGIN SCENE";
        ToyFont.Draw(message, new Vector2(cx, cy + 20f * unit), 30f * unit, Color.white, wide);
        if (client.Ready && ToyFont.Button(new Rect(cx - 110f * unit, cy + 60f * unit, 220f * unit, 54f * unit), "RETRY", gold))
            client.ContinueToNextLevel();
    }
}
