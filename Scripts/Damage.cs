using Godot;

public partial class Damage : Label3D
{
    public override void _Ready()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public override void _EnterTree()
    {
        Pop();
    }

    private void Pop()
    {
        Tween tween = GetTree().CreateTween();

        tween.TweenProperty(this, "scale", new Vector3(2, 2, 2), 0.1f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);

        tween.Chain().TweenProperty(this, "scale", Vector3.One, 0.1f);

        tween.Finished += QueueFree;
    }
}