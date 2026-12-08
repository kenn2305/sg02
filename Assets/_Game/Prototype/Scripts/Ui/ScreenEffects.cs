using UnityEngine;

public static class ScreenUnit
{
    public static float Value => Screen.height / 720f;
}

public class ScreenShake
{
    private float until, amount;

    public void Start(float seconds, float strength)
    {
        if (seconds <= 0f) return;
        until = Time.time + seconds;
        amount = strength;
    }

    public Vector3 Offset => Time.time < until ? (Vector3)(Random.insideUnitCircle * amount) : Vector3.zero;
}

public static class ScreenCut
{
    public static void Draw(float t, float angle, float lit)
    {
        if (t < 0f || t >= 0.35f) return;
        var matrix = GUI.matrix;
        var color = GUI.color;
        var middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        GUIUtility.RotateAroundPivot(angle, middle);
        float length = Screen.width * 1.2f * Mathf.Clamp01(t / 0.12f), thick = 22f * ScreenUnit.Value * (1f - t / 0.35f);
        GUI.color = new Color(1f, 0.95f, 0.9f, lit);
        GUI.DrawTexture(new Rect(middle.x - Screen.width * 0.6f, middle.y - thick * 0.5f, length, thick), Texture2D.whiteTexture);
        GUI.matrix = matrix;
        GUI.color = color;
    }
}

public class ScreenFlash
{
    private const float WashTime = 0.9f;

    private EffectLook look;
    private float at;

    public void Play(EffectLook effect)
    {
        look = effect;
        at = Time.unscaledTime;
    }

    public void Clear() => look = null;

    public void Draw(float lit)
    {
        if (look == null) return;
        float t = Time.unscaledTime - at;
        if (t < WashTime)
        {
            var old = GUI.color;
            var wash = look.Wash;
            wash.a = 0.32f * (1f - t / WashTime) * lit;
            GUI.color = wash;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
        look.Overlay(t, lit);
    }
}
