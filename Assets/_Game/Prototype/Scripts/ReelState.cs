using System;
using UnityEngine;

public class ReelState
{
    public enum Mode { Spin, Slow, Landing, Correct, Wrong }

    public Mode mode = Mode.Spin;
    public double offset;
    public float speed;
    public int phase;
    public int result = -1;
    public float resultAt = -100f, respinAt = -100f;
    public bool justLanded;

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
        to = b + Mod(symbol - phase - b, 8);
        dur = Mathf.Clamp(3f * (float)(to - from) / Mathf.Max(speed, 0.5f), 0.35f, 1.6f);
        t0 = Time.time;
        mode = Mode.Landing;
    }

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

    public void SetDone(int symbol)
    {
        result = symbol;
        offset = Mod(symbol - phase, 8);
        mode = Mode.Correct;
    }

     public static int Mod(long a, int n) => (int)(((a % n) + n) % n);
}
