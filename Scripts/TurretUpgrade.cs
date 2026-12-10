using Godot;

[GlobalClass]
public partial class TurretUpgrade : Upgrade
{
	[Export] public float Speed { get; set; }
	[Export] public int MaxTurrets { get; set; }
	[Export] public float TurretLifetime { get; set; }
	[Export] public float FireInterval { get; set; }
	[Export] public float AttackRange { get; set; }
}