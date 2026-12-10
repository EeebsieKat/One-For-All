using Godot;

[GlobalClass]
public partial class XpGem : PickupResource
{
    [Export]
    public float Xp { get; set; } = 10.0f;

    public override void Activate()
    {
        base.Activate();

        // Cast PlayerReference to Player and call GainXp, converting float Xp to int
        if (PlayerReference is Player player)
        {
            player.GainXp((int)Xp);
        }
    }
}