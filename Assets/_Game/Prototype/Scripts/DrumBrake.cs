using System;

public readonly struct DrumBrake
{
    private readonly double from;
    private readonly float speed, coast, brake;

    public DrumBrake(double from, float speed, int face, int faces, float brake)
    {
        this.from = from;
        this.speed = speed;
        this.brake = brake;
        double distance = speed * brake * 0.5;
        long earliest = (long)Math.Ceiling(from + distance);
        End = earliest + ReelState.Mod(face - earliest, faces);
        coast = (float)((End - from - distance) / speed);
    }

    public double End { get; }
    public float Duration => coast + brake;

    public double At(float time)
    {
        if (time >= Duration) return End;
        if (time < coast) return from + speed * time;
        float braking = time - coast;
        return from + speed * (coast + braking - braking * braking / (2f * brake));
    }
}
