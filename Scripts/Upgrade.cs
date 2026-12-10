using Godot;

[GlobalClass]
public partial class Upgrade : Resource
{
    [Export] public float Damage { get; set; }
    [Export] public float Cooldown { get; set; }

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; }
}