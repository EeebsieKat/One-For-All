using Godot;

[GlobalClass]
public partial class Gold : PickupResource
{
    [Export]
    public int GoldAmount { get; set; } = 5;

    [Export]
    public Texture2D Icon;

    public override void Activate()
    {
        base.Activate();

        if (PlayerReference is Player player && GodotObject.IsInstanceValid(player))
        {
            player.GainGold(GoldAmount);
        }
    }
}