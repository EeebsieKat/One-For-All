using Godot;

[GlobalClass]
public partial class ChestResource : PickupResource
{
    public override void Activate()
    {
        base.Activate();

        if (PlayerReference is Player player && GodotObject.IsInstanceValid(player))
        {
            player.OpenChest();
        }
    }
}