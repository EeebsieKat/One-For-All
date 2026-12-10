using Godot;

[GlobalClass]
public partial class TriShotUpgrade : Upgrade
{
	[Export] public float Speed { get; set; }
	[Export] public float SpreadAngleDeg { get; set; }
}