using Godot;

[GlobalClass]
public partial class CircularUpgrade : Upgrade
{
    [Export] public float AngularSpeed { get; set; }
    [Export] public int Amount { get; set; }
    [Export] public float Radius { get; set; }
}