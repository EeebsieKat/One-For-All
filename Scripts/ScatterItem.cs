using Godot;

[GlobalClass]
public partial class ScatterItem : Resource
{
    [Export]
    public PackedScene Scene { get; set; }

    [Export(PropertyHint.Range, "0.0,100.0,0.1,or_greater")]
    public float Weight { get; set; } = 1.0f;

    [Export]
    public float MinScale { get; set; } = 0.85f;

    [Export]
    public float MaxScale { get; set; } = 1.15f;

    [Export]
    public bool RandomYRotation { get; set; } = true;
}