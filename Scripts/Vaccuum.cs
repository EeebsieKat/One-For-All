using Godot;

[GlobalClass]
public partial class Vaccuum : PickupResource
{
    public override void Activate()
    {
        base.Activate();

        if (PlayerReference != null && GodotObject.IsInstanceValid(PlayerReference))
        {
            PlayerReference.GetTree()?.CallGroup("Pickups", nameof(Pickups.Follow), PlayerReference, true);
        }
    }
}