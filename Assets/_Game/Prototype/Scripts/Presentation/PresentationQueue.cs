using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public interface IStep
{
    IEnumerator Play();
}

public class PresentationQueue
{
    private readonly Queue<IStep> steps = new();
    private readonly Action onBroken;
    private IEnumerator current;

    public PresentationQueue(Action onBroken) => this.onBroken = onBroken;

    public bool Busy => current != null || steps.Count > 0;

    public void Add(IStep step) => steps.Enqueue(step);

    public void Clear()
    {
        steps.Clear();
        current = null;
    }

    public void Tick()
    {
        while (current != null || steps.Count > 0)
        {
            try
            {
                current ??= steps.Dequeue().Play();
                if (current.MoveNext()) return;
                current = null;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Clear();
                onBroken();
            }
        }
    }
}
