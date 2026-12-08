using System;
using UnityEngine;

public class ReelState
{
    public enum Mode { Spin, Slow, Landing, Correct, Wrong }
    public enum Style { Normal, Debuff, Boss }

    public Mode mode = Mode.Spin;
    public double offset;
    public float speed;
    public int phase;
    public int result = -1;
    public float resultAt = -100f, respinAt = -100f;
    public bool justLanded;
    // how much of the bounce hop is still shown (fades out when the box is stopped)
    public float bounceWeight;
    // faces round the drum (8, or fewer for Special, Debuff and Boss boxes) and the look of the stop animation
    public int faces = 8;
    public Style style;
    // "win" (jackpot) or a Mini boss debuff: it has its own animation; null otherwise
    public string effect;
    // run once when the drum comes to rest, so the news does not arrive before the face does
    public Action onLand;

    double from, to;
    float t0, dur;
    bool landCorrect;

    public void Tick(float dt, float spinSpeed, float slowSpeed)
    {
        switch (mode)
        {
            case Mode.Spin:
                speed = spinSpeed;
                offset += speed * dt;
                break;
            case Mode.Slow:
                speed = Mathf.MoveTowards(speed, slowSpeed, spinSpeed * 2f * dt);
                offset += speed * dt;
                break;
            case Mode.Landing:
                float t = Mathf.Clamp01((Time.time - t0) / dur);
                offset = from + (to - from) * (1 - Mathf.Pow(1 - t, 3));
                if (t >= 1f)
                {
                    mode = landCorrect ? Mode.Correct : Mode.Wrong;
                    resultAt = Time.time;
                    justLanded = true;
                }
                break;
        }
    }

    public void BeginStop()
    {
        if (mode == Mode.Spin)
        {
            mode = Mode.Slow;
        }
    }

    public void Land(int symbol, bool correct)
    {
        result = symbol;
        landCorrect = correct;
        from = offset;
        long b = (long)System.Math.Floor(offset) + 2;
        to = b + Mod(symbol - phase - b, faces);
        dur = Mathf.Clamp(3f * (float)(to - from) / Mathf.Max(speed, 0.5f), 0.35f, 1.6f);
        t0 = Time.time;
        mode = Mode.Landing;
    }

    // a finished box that is rolled again (a Special box)
    public void StartSpin() => mode = Mode.Spin;

    public void Respin()
    {
        if (mode != Mode.Wrong) return;
        mode = Mode.Spin;
        respinAt = Time.time;
    }

    // a box the server still counts as missed when the game is reopened
    public void SetWrong()
    {
        mode = Mode.Wrong;
        resultAt = Time.time - 10f;
    }

    // done where it is, with no landing and no celebration (an Imposter is not a win)
    public void Freeze()
    {
        offset = System.Math.Round(offset);
        mode = Mode.Correct;
        resultAt = -100f;
        justLanded = false;
    }

    public void SetDone(int symbol)
    {
        result = symbol;
        offset = Mod(symbol - phase, faces);
        mode = Mode.Correct;
    }

     public static int Mod(long a, int n) => (int)(((a % n) + n) % n);
}
