using System;
using UnityEngine;

public class CarouselCursor
{
    private readonly LevelBoxes boxes;
    private readonly float maxJumpSlide;

    public long View { get; private set; }
    public float Offset { get; private set; }
    public float MovedAt { get; private set; } = -100f;
    public int Direction { get; private set; }

    public CarouselCursor(LevelBoxes boxes, float maxJumpSlide)
    {
        this.boxes = boxes;
        this.maxJumpSlide = maxJumpSlide;
    }

    public void Reset()
    {
        View = Math.Clamp(boxes.Frontier, 0, Math.Max(0, boxes.Count - 1));
        Offset = 0;
        MovedAt = -100f;
    }

    public void Move(long distance)
    {
        if (boxes.Count <= 0) return;
        long old = View;
        long target = distance > 0 && View > long.MaxValue - distance ? long.MaxValue : View + distance;
        View = Math.Clamp(target, 0, boxes.Count - 1);
        Offset = Mathf.Clamp(Offset - (View - old), -maxJumpSlide, maxJumpSlide);
        if (View == old) return;
        MovedAt = Time.time;
        Direction = View > old ? 1 : -1;
    }

    public void MoveTo(long box) => Move(box - View);

    public bool TryJump(long boxNumber)
    {
        if (boxNumber < 1 || boxNumber > boxes.Count) return false;
        MoveTo(boxNumber - 1);
        return true;
    }

    public void Slide(float sharpness, float dt) => Offset = Mathf.Lerp(Offset, 0, 1 - Mathf.Exp(-sharpness * dt));
}
