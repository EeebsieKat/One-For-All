using Godot;

[GlobalClass]
public partial class Death : PickupResource
{
    public override void Activate()
    {
        base.Activate();

        if (PlayerReference != null && GodotObject.IsInstanceValid(PlayerReference))
        {
            PlayerReference.GetTree()?.CallGroup("Enemy", nameof(Enemy.DropItem));
        }
    }
}