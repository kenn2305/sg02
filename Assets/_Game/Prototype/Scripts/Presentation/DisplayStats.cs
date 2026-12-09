using Newtonsoft.Json.Linq;
using UnityEngine;

public class DisplayStats
{
    public int Hp { get; private set; }
    public int HpMax { get; private set; } = 100;
    public int Tokens { get; private set; }
    public int TokenCap { get; private set; } = 8;
    public int Gold { get; private set; }
    public int Poison { get; private set; }
    public int Rain { get; private set; }
    public int Haunted { get; private set; }
    public int Imposter { get; private set; }
    public int Betrayer { get; private set; }
    public long BounceReel { get; private set; } = -1;

    public void Snap(RunState state)
    {
        Hp = state.Hp;
        HpMax = state.HpMax;
        Tokens = state.Tokens;
        TokenCap = state.TokenCap;
        Gold = state.Gold;
        SnapCurses(state);
        BounceReel = state.BounceReel;
    }

    public void SnapCurses(RunState state)
    {
        Poison = state.Poison;
        Rain = state.Rain;
        Haunted = state.Haunted;
        Imposter = state.Imposter;
        Betrayer = state.Betrayer;
    }

    public void Apply(JToken change)
    {
        string type = (string)change["type"];
        if (type == "hp") Hp = Mathf.Clamp(Hp + (int)change["amount"], 0, HpMax);
        else if (type == "tokens") Tokens = Mathf.Clamp(Tokens + (int)change["amount"], 0, TokenCap);
        else if (type == "gold") Gold += (int)change["amount"];
    }
}
