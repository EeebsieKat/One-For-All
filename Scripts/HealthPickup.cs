using Godot;

[GlobalClass]
public partial class HealthPickup : PickupResource
{
    [Export]
    public float Amount { get; set; } = 20f;

    public override void Activate()
    {
        base.Activate();

        if (PlayerReference is Player player && GodotObject.IsInstanceValid(player))
        {
            player.Health += Amount;
        }
    }
}