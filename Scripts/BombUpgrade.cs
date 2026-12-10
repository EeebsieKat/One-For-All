using Godot;

[GlobalClass]
public partial class BombUpgrade : Upgrade
{
	[Export] public float FuseTime { get; set; }
	[Export] public float ExplosionRadius { get; set; }
	[Export] public float ThrowDistance { get; set; }
}