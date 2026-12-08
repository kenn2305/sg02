using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ReelInput : IDisposable
{
    private readonly InputAction click, tap, left, right;

    public static bool Typing => GUIUtility.keyboardControl != 0;

    public ReelInput(Action<Vector2> onClick, Action onTap, Action onPrev, Action onNext)
    {
        click = new InputAction(type: InputActionType.Button, binding: "<Pointer>/press");
        click.performed += _ => { if (Pointer.current != null) onClick(Pointer.current.position.ReadValue()); };
        tap = new InputAction(binding: "<Keyboard>/space");
        tap.AddBinding("<Keyboard>/enter");
        tap.performed += _ => { if (!Typing) onTap(); };
        left = new InputAction(binding: "<Keyboard>/leftArrow");
        left.performed += _ => { if (!Typing) onPrev(); };
        right = new InputAction(binding: "<Keyboard>/rightArrow");
        right.performed += _ => { if (!Typing) onNext(); };
        click.Enable();
        tap.Enable();
        left.Enable();
        right.Enable();
    }

    public void Dispose()
    {
        click.Dispose();
        tap.Dispose();
        left.Dispose();
        right.Dispose();
    }
}

public class CheatCode
{
    private readonly Key[] word;
    private readonly Action unlocked;
    private int index;

    public CheatCode(Action unlocked, params Key[] word)
    {
        this.unlocked = unlocked;
        this.word = word;
    }

    public void Read()
    {
        var keyboard = Keyboard.current;
        if (ReelInput.Typing || keyboard == null || !keyboard.anyKey.wasPressedThisFrame) return;
        for (Key k = Key.A; k <= Key.Z; k++)
        {
            if (!keyboard[k].wasPressedThisFrame) continue;
            if (k == word[index]) index++;
            else index = k == word[0] ? 1 : 0;
            if (index < word.Length) continue;
            index = 0;
            unlocked();
        }
    }
}
