using UnityEngine;

public enum ReelMode { Spin, Waiting, Landing, Correct, Wrong }

public class ReelState
{
    private const float BrakeTime = 1.1f, SlowestLanding = 4f;

    private DrumBrake brake;
    private float startedAt;
    private bool landCorrect;

    public ReelState(int phase, double offset, int faces)
    {
        Phase = phase;
        Offset = offset;
        Faces = faces;
    }

    public ReelMode Mode { get; private set; } = ReelMode.Spin;
    public double Offset { get; private set; }
    public float Speed { get; private set; }
    public int Phase { get; }
    public int Faces { get; private set; }
    public int Result { get; private set; } = -1;
    public float ResultAt { get; private set; } = -100f;
    public float RespinAt { get; private set; } = -100f;
    public float BounceWeight { get; private set; }
    public EffectLook Look { get; private set; } = Looks.Plain;

    public bool Rolling => Mode == ReelMode.Spin || Mode == ReelMode.Waiting;

    public void Tick(float dt, float spinSpeed)
    {
        switch (Mode)
        {
            case ReelMode.Spin:
            case ReelMode.Waiting:
                Speed = spinSpeed;
                Offset += Speed * dt;
                break;
            case ReelMode.Landing:
                float t = Time.time - startedAt;
                Offset = brake.At(t);
                if (t >= brake.Duration)
                {
                    Mode = landCorrect ? ReelMode.Correct : ReelMode.Wrong;
                    ResultAt = Time.time;
                }
                break;
        }
    }

    public void UseFaces(int faces) => Faces = faces;

    public void Hop(bool hopping, float dt) => BounceWeight = Mathf.MoveTowards(BounceWeight, hopping ? 1f : 0f, dt * 6f);

    public void BeginStop()
    {
        if (Mode == ReelMode.Spin) Mode = ReelMode.Waiting;
    }

    public void Land(int symbol, bool correct, EffectLook look)
    {
        Look = look;
        Result = symbol;
        landCorrect = correct;
        brake = new DrumBrake(Offset, Mathf.Max(Speed, SlowestLanding), Mod(symbol - Phase, Faces), Faces, BrakeTime);
        startedAt = Time.time;
        Mode = ReelMode.Landing;
    }

    public void StartSpin() => Mode = ReelMode.Spin;

    public void Respin()
    {
        if (Mode != ReelMode.Wrong) return;
        Mode = ReelMode.Spin;
        RespinAt = Time.time;
    }

    public void SetWrong()
    {
        Mode = ReelMode.Wrong;
        ResultAt = Time.time - 10f;
    }

    public void Freeze()
    {
        Offset = System.Math.Round(Offset);
        Mode = ReelMode.Correct;
        ResultAt = -100f;
    }

    public void Celebrate(int symbol)
    {
        Look = Looks.Plain;
        SetDone(symbol);
        ResultAt = Time.time;
    }

    public void React(EffectLook look)
    {
        Look = look;
        ResultAt = Time.time;
    }

    public void SetDone(int symbol)
    {
        Result = symbol;
        Offset = Mod(symbol - Phase, Faces);
        Mode = ReelMode.Correct;
    }

    public static int Mod(long a, int n) => (int)(((a % n) + n) % n);
}
