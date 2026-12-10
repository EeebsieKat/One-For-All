using Godot;

[GlobalClass]
public partial class EnemyType : Resource
{
    [Export] public string Title;
    [Export] public PackedScene ModelScene;
    [Export] public float Health;
    [Export] public float Damage;
    [Export] public AudioStream HitSound;

    [Export] public Godot.Collections.Array<PickupResource> Drops;
}