using Godot;
using Godot.Collections;

[GlobalClass]
public partial class PassiveItem : Item
{
	[Export] public Array<Stats> Upgrades = new();

	public Node3D PlayerReference { get; set; }

	public override bool MaxLevelReached()
	{
		return base.MaxLevelReached() || Upgrades.Count == 0;
	}

	public override bool IsUpgradable()
	{
		return !MaxLevelReached();
	}

	public override void UpgradeItem()
	{
		if (!IsUpgradable())
			return;

		int index = Level - 1;
		if (index < 0 || index >= Upgrades.Count || Upgrades[index] == null)
			return;

		UpgradeItem(Upgrades[index]);
	}

	public void UpgradeItem(Stats statsUpgrade)
	{
		if (!IsUpgradable() || statsUpgrade == null)
			return;

		if (PlayerReference is Player player)
		{
			player.MaxHealth += statsUpgrade.MaxHealth;
			player.Recovery += statsUpgrade.Recovery;
			player.Armor += statsUpgrade.Armor;
			player.MovementSpeed += statsUpgrade.MovementSpeed;
			player.Might += statsUpgrade.Might;
			player.Area += statsUpgrade.Area;
			player.Magnet += statsUpgrade.Magnet;
			player.Growth += statsUpgrade.Growth;
		}

		Level += 1;
	}
}