using UnityEngine;

public abstract class TextStyle
{
    public static readonly TextStyle Damage = new DamageStyle();
    public static readonly TextStyle Heal = new HealStyle();
    public static readonly TextStyle Gold = new GoldStyle();
    public static readonly TextStyle Token = new TokenStyle();
    public static readonly TextStyle Loss = new LossStyle();
    public static readonly TextStyle Title = new TitleStyle();

    public virtual float Life => 0.7f;
    public virtual float Size => 40f;
    public virtual float Stack => 36f;
    public virtual Color Color => Color.white;
    public abstract Vector2 Origin { get; }
    public abstract Vector2 Path(float u);
    public virtual float Scale(float u) => Punch(u, 1.5f);

    protected static float Punch(float u, float from) => Mathf.Lerp(from, 1f, u / 0.18f);

    protected static float EaseOut(float u) => 1f - (1f - u) * (1f - u);
}

public class DamageStyle : TextStyle
{
    public override float Size => 58f;
    public override Color Color => new Color(1f, 0.25f, 0.18f);
    public override Vector2 Origin => new Vector2(0.54f, 0.5f);
    public override Vector2 Path(float u) => new Vector2(150f * u, -190f * u + 230f * u * u);
    public override float Scale(float u) => Punch(u, 2.2f);
}

public class HealStyle : TextStyle
{
    public override float Size => 46f;
    public override Color Color => new Color(0.35f, 1f, 0.4f);
    public override Vector2 Origin => new Vector2(0.46f, 0.52f);
    public override Vector2 Path(float u) => new Vector2(Mathf.Sin(u * Mathf.PI * 2f) * 14f, -130f * EaseOut(u));
}

public class GoldStyle : TextStyle
{
    public override Color Color => new Color(1f, 0.84f, 0.25f);
    public override Vector2 Origin => new Vector2(0.43f, 0.62f);
    public override Vector2 Path(float u) => new Vector2(-80f * u, -70f * u - 55f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * (1f - u));
}

public class TokenStyle : TextStyle
{
    public override float Size => 36f;
    public override Color Color => new Color(0.4f, 0.8f, 1f);
    public override Vector2 Origin => new Vector2(0.57f, 0.62f);
    public override Vector2 Path(float u) => new Vector2(90f * EaseOut(u), -100f * EaseOut(u));
    public override float Scale(float u) => u < 0.1f ? Mathf.Lerp(0.3f, 1.6f, u / 0.1f) : Mathf.Lerp(1.6f, 1f, (u - 0.1f) / 0.15f);
}

public class LossStyle : TextStyle
{
    public override Color Color => new Color(0.85f, 0.55f, 0.15f);
    public override Vector2 Origin => new Vector2(0.44f, 0.54f);
    public override Vector2 Path(float u) => new Vector2(-70f * u, -60f * u + 200f * u * u);
}

public class TitleStyle : TextStyle
{
    public override float Life => 0.85f;
    public override float Size => 36f;
    public override Vector2 Origin => new Vector2(0.5f, 0.73f);
    public override Vector2 Path(float u) => new Vector2(u < 0.25f ? Mathf.Sin(u * 90f) * 8f * (1f - u * 4f) : 0f, 0f);
    public override float Scale(float u) => Punch(u, 1.8f);
}
