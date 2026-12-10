using Godot;

[GlobalClass]
public partial class LightningUpgrade : Upgrade
{
	[Export] public int ChainCount { get; set; }
	[Export] public float ChainRange { get; set; }
	[Export] public float BoltDuration { get; set; }
}