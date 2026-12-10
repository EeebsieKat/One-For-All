using Godot;

[GlobalClass]
public partial class ShotgunUpgrade : Upgrade
{
	[Export] public float Speed { get; set; }
	[Export] public int PelletCount { get; set; }
	[Export] public float ConeSpreadDeg { get; set; }
}