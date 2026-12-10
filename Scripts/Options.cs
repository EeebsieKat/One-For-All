using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class Options : HBoxContainer
{
	private enum OptionKind
	{
		WeaponUpgrade,
		WeaponEvolution,
		PassiveUpgrade
	}

	private record UpgradeOption(
		OptionKind Kind,
		Item Item,
		Upgrade WeaponUpgrade = null,
		Stats PassiveStats = null
	);

	[Export] private HBoxContainer _weapons;
	[Export] private HBoxContainer _passiveSlots;
	[Export] private GpuParticles2D Particles;
	[Export] private Label OptionsTitle;
	[Export] private ColorRect Dimmer;
	[Export] private Control UI;

	// Preload the option slot scene
	private readonly PackedScene _optionSlotScene = GD.Load<PackedScene>("res://Scenes/OptionSlot.tscn");

	public override void _Ready()
	{
		if (_optionSlotScene == null)
		{
			GD.PushWarning("[Options] Failed to preload res://Scenes/OptionSlot.tscn!");
		}

		Hide();
		SetHudVisibility(showHud: true);
	}

	public void CloseOption()
	{
		GD.Print("[Options] CloseOption() called.");
		Hide();
		SetHudVisibility(showHud: true);
		GetTree().Paused = false;
	}

	private void SetHudVisibility(bool showHud)
	{
		if (showHud)
		{
			if (Particles != null) Particles.Hide();
			if (OptionsTitle != null) OptionsTitle.Hide();
			if (Dimmer != null) Dimmer.Hide();
			if (UI != null) UI.Show();
			if (_weapons != null) _weapons.Show();
			if (_passiveSlots != null) _passiveSlots.Show();
		}
		else
		{
			if (Particles != null) Particles.Show();
			if (OptionsTitle != null) OptionsTitle.Show();
			if (Dimmer != null) Dimmer.Show();
			if (UI != null) UI.Hide();
			if (_weapons != null) _weapons.Hide();
			if (_passiveSlots != null) _passiveSlots.Hide();
		}
	}

	// Extract Item resources from a slot container (Slot or PassiveSlot)
	private List<Item> GetAvailableResourcesIn(HBoxContainer container)
	{
		List<Item> resources = new();
		if (container == null)
		{
			GD.PushWarning("[Options] GetAvailableResourcesIn: container reference is null.");
			return resources;
		}

		foreach (Node child in container.GetChildren())
		{
			if (child is Slot slot && slot.Item != null)
			{
				resources.Add(slot.Item);
				continue;
			}

			if (child is PassiveSlot passiveSlot && passiveSlot.Item != null)
			{
				resources.Add(passiveSlot.Item);
				continue;
			}

			Variant itemVar = child.Get("Item");
			if (itemVar.VariantType != Variant.Type.Nil)
			{
				Item item = itemVar.As<Item>();
				if (item != null)
				{
					resources.Add(item);
				}
			}
		}

		return resources;
	}

	// Return all currently upgradable weapons and passive items
	public List<Item> GetAvailableUpgrades()
	{
		List<Item> upgrades = new();

		foreach (Item weaponItem in GetAvailableResourcesIn(_weapons))
		{
			if (weaponItem is Weapon weapon && weapon.IsUpgradable())
			{
				upgrades.Add(weapon);
			}
		}

		foreach (Item passiveItem in GetAvailableResourcesIn(_passiveSlots))
		{
			if (passiveItem is PassiveItem passive && passive.IsUpgradable())
			{
				upgrades.Add(passive);
			}
		}

		return upgrades;
	}

	// Godot Array<Item> overload if needed for cross-script/Inspector interop
	public Godot.Collections.Array<Item> GetAvailableUpgradesGodotArray()
	{
		return new Godot.Collections.Array<Item>(GetAvailableUpgrades());
	}

	private bool HasRequiredPassive(Weapon weapon, List<Item> passivesAvailable)
	{
		if (weapon.ItemNeeded == null)
			return false;

		if (passivesAvailable.Contains(weapon.ItemNeeded))
			return true;

		// Fallback in case the resource was duplicated in the editor/Inspector
		return passivesAvailable.OfType<PassiveItem>()
			.Any(p => !string.IsNullOrEmpty(weapon.ItemNeeded.Title) && p.Title == weapon.ItemNeeded.Title);
	}

	// Collect candidate upgrade or evolution options for a single Item
	private void CollectOptionsForItem(Item item, List<Item> passivesAvailable, List<UpgradeOption> pool)
	{
		if (item == null)
			return;

		if (item is Weapon weapon)
		{
			GD.Print($"[Options] Checking Weapon '{weapon.Title}' | Lvl={weapon.Level}/{weapon.MaxLevel} | MaxReached={weapon.MaxLevelReached()} | UpgradesCount={weapon.Upgrades?.Count ?? 0} | Evolution={weapon.Evolution?.Title ?? "None"}");

			if (weapon.MaxLevelReached())
			{
				if (weapon.Evolution != null && HasRequiredPassive(weapon, passivesAvailable))
				{
					pool.Add(new UpgradeOption(OptionKind.WeaponEvolution, weapon));
					GD.Print($"[Options] -> Added Evolution option for '{weapon.Title}' -> '{weapon.Evolution.Title}'.");
				}
				else
				{
					GD.Print($"[Options] -> Weapon '{weapon.Title}' at max level but cannot evolve (Evolution null or missing passive '{weapon.ItemNeeded?.Title}').");
				}
				return;
			}

			if (weapon.IsUpgradable() && weapon.Upgrades != null && weapon.Upgrades.Count > 0)
			{
				int added = 0;
				foreach (Upgrade upgrade in weapon.Upgrades)
				{
					if (upgrade != null)
					{
						pool.Add(new UpgradeOption(OptionKind.WeaponUpgrade, weapon, WeaponUpgrade: upgrade));
						added++;
					}
				}
				GD.Print($"[Options] -> Added {added} weapon upgrades for '{weapon.Title}'.");
			}
			else
			{
				GD.Print($"[Options] -> Weapon '{weapon.Title}' not upgradable or Upgrades list empty.");
			}
		}
		else if (item is PassiveItem passive)
		{
			GD.Print($"[Options] Checking Passive '{passive.Title}' | Lvl={passive.Level}/{passive.MaxLevel} | MaxReached={passive.MaxLevelReached()} | UpgradesCount={passive.Upgrades?.Count ?? 0}");

			if (passive.MaxLevelReached())
			{
				GD.Print($"[Options] -> Passive '{passive.Title}' reached max level or has no upgrades.");
				return;
			}

			if (passive.IsUpgradable() && passive.Upgrades != null && passive.Upgrades.Count > 0)
			{
				int added = 0;
				foreach (Stats stats in passive.Upgrades)
				{
					if (stats != null)
					{
						pool.Add(new UpgradeOption(OptionKind.PassiveUpgrade, passive, PassiveStats: stats));
						added++;
					}
				}
				GD.Print($"[Options] -> Added {added} passive upgrades for '{passive.Title}'.");
			}
			else
			{
				GD.Print($"[Options] -> Passive '{passive.Title}' not upgradable or Upgrades list empty.");
			}
		}
	}

	private void ShuffleList<T>(List<T> list)
	{
		for (int i = list.Count - 1; i > 0; i--)
		{
			int j = GD.RandRange(0, i);
			(list[i], list[j]) = (list[j], list[i]);
		}
	}

	// Instantiate and configure an OptionSlot for a chosen UpgradeOption
	private int AddOption(UpgradeOption option)
	{
		if (_optionSlotScene == null)
		{
			GD.PushWarning("[Options] AddOption: _optionSlotScene is null.");
			return 0;
		}

		if (option == null || option.Item == null)
			return 0;

		if (option.Kind != OptionKind.WeaponEvolution && !option.Item.IsUpgradable())
		{
			GD.Print($"[Options] AddOption skipped '{option.Item.Title}' because IsUpgradable() is false.");
			return 0;
		}

		OptionSlot optionSlot = _optionSlotScene.Instantiate<OptionSlot>();
		AddChild(optionSlot);

		if (option.Kind == OptionKind.WeaponUpgrade)
		{
			optionSlot.Setup(option.Item, upgrade: option.WeaponUpgrade);
		}
		else if (option.Kind == OptionKind.WeaponEvolution)
		{
			optionSlot.Setup(option.Item);
		}
		else
		{
			optionSlot.Setup(option.Item, statsUpgrade: option.PassiveStats);
		}

		return 1;
	}

	public void ShowOption()
	{
		GD.Print("[Options] ShowOption() called.");

		List<Item> weaponsAvailable = GetAvailableResourcesIn(_weapons);
		List<Item> passivesAvailable = GetAvailableResourcesIn(_passiveSlots);

		GD.Print($"[Options] Found {weaponsAvailable.Count} weapons and {passivesAvailable.Count} passives.");

		if (weaponsAvailable.Count == 0 && passivesAvailable.Count == 0)
		{
			GD.PushWarning("[Options] Aborting ShowOption(): no weapons or passives found in slot containers.");
			return;
		}

		foreach (Node slot in GetChildren())
		{
			slot.QueueFree();
		}

		var upgradePool = new List<UpgradeOption>();

		foreach (Item weaponItem in weaponsAvailable)
		{
			CollectOptionsForItem(weaponItem, passivesAvailable, upgradePool);
		}

		foreach (Item passiveItem in passivesAvailable)
		{
			CollectOptionsForItem(passiveItem, passivesAvailable, upgradePool);
		}

		GD.Print($"[Options] Total raw options in pool: {upgradePool.Count}");

		if (upgradePool.Count == 0)
		{
			GD.PushWarning("[Options] Aborting ShowOption(): upgradePool is empty!");
			return;
		}

		// Fisher-Yates shuffle so every option has an equal, unbiased chance
		ShuffleList(upgradePool);

		// Deduplicate so we pick distinct options first
		var uniqueOptions = upgradePool
			.GroupBy(opt => opt.Kind switch
			{
				OptionKind.WeaponUpgrade => (object)(opt.Kind, opt.Item, opt.WeaponUpgrade),
				OptionKind.WeaponEvolution => (object)(opt.Kind, opt.Item),
				_ => (object)(opt.Kind, opt.Item, opt.PassiveStats)
			})
			.Select(g => g.First())
			.ToList();

		// Build a list of exactly 3 cards whenever at least 1 option exists
		var finalOptions = new List<UpgradeOption>(3);

		for (int i = 0; i < Mathf.Min(3, uniqueOptions.Count); i++)
		{
			finalOptions.Add(uniqueOptions[i]);
		}

		// Pad up to 3 cards from available options if there are fewer than 3 unique options
		while (finalOptions.Count < 3)
		{
			int randomIndex = GD.RandRange(0, upgradePool.Count - 1);
			finalOptions.Add(upgradePool[randomIndex]);
		}

		// Shuffle the final 3 cards so repeated/padded options don't always sit at the end
		ShuffleList(finalOptions);

		int addedOptions = 0;
		for (int i = 0; i < finalOptions.Count; i++)
		{
			addedOptions += AddOption(finalOptions[i]);
		}

		GD.Print($"[Options] Added {addedOptions} option slots. IsVisibleInTree before Show(): {IsVisibleInTree()}");

		if (addedOptions == 0)
		{
			GD.PushWarning("[Options] Aborting ShowOption(): 0 option slots were added.");
			return;
		}

		Show();
		SetHudVisibility(showHud: false);
		GetTree().Paused = true;
		GD.Print($"[Options] Shown! Visible={Visible}, IsVisibleInTree={IsVisibleInTree()}, ProcessMode={ProcessMode}, TreePaused={GetTree().Paused}");
	}
}