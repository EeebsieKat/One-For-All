using Godot;

public partial class OptionSlot : Button
{
	private Item _item;
	private TextureRect _textureRect;
	private Label _levelLabel;
	private Label _descriptionLabel;
	private bool _activatedThisOpen = false;

	public Upgrade Upgrade { get; private set; }
	public Stats StatsUpgrade { get; private set; }

	[Export]
	public Item Item
	{
		get => _item;
		set
		{
			_item = value;
			_activatedThisOpen = false;
			RefreshVisuals();
		}
	}

	public override void _Ready()
	{
		_textureRect = GetNodeOrNull<TextureRect>("TextureRect");
		_levelLabel = GetNodeOrNull<Label>("Label");
		_descriptionLabel = GetNodeOrNull<Label>("Description");

		// Let clicks on child visuals pass straight through to the Button
		if (_textureRect != null) _textureRect.MouseFilter = MouseFilterEnum.Ignore;
		if (_levelLabel != null) _levelLabel.MouseFilter = MouseFilterEnum.Ignore;
		if (_descriptionLabel != null) _descriptionLabel.MouseFilter = MouseFilterEnum.Ignore;

		var ninePatch = GetNodeOrNull<NinePatchRect>("NinePatchRect");
		if (ninePatch != null) ninePatch.MouseFilter = MouseFilterEnum.Ignore;

		Pressed += OnButtonPressed;
		RefreshVisuals();
	}

	public void Setup(Item item, Upgrade upgrade = null, Stats statsUpgrade = null)
	{
		Upgrade = upgrade;
		StatsUpgrade = statsUpgrade;
		Item = item;
		RefreshVisuals();
	}

	private void RefreshVisuals()
	{
		if (_item == null)
			return;

		// Handle weapon evolution card display when at max level
		if (_item is Weapon weapon && weapon.MaxLevelReached() && weapon.Evolution != null)
		{
			if (_textureRect != null)
				_textureRect.Texture = weapon.Evolution.Icon;

			if (_levelLabel != null)
				_levelLabel.Text = string.Empty;

			if (_descriptionLabel != null)
				_descriptionLabel.Text = "EVOLUTION";

			return;
		}

		if (_textureRect != null)
			_textureRect.Texture = _item.Icon;

		if (_levelLabel != null)
			_levelLabel.Text = $"Lvl {_item.Level + 1}";

		if (_descriptionLabel != null)
			_descriptionLabel.Text = ResolveDescription(_item);
	}

	private Slot FindSlotForWeapon(Weapon weapon)
	{
		if (weapon.Slot != null)
			return weapon.Slot;

		Node root = GetTree()?.CurrentScene;
		if (root == null)
			return null;

		return FindSlotRecursive(root, weapon);
	}

	private Slot FindSlotRecursive(Node node, Weapon weapon)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Slot slot && slot.Item == weapon)
				return slot;

			Slot found = FindSlotRecursive(child, weapon);
			if (found != null)
				return found;
		}
		return null;
	}

	private Player FindPlayerInScene()
	{
		Node root = GetTree()?.CurrentScene;
		if (root == null)
			return null;

		return FindPlayerRecursive(root);
	}

	private Player FindPlayerRecursive(Node node)
	{
		if (node is Player p)
			return p;

		foreach (Node child in node.GetChildren())
		{
			Player found = FindPlayerRecursive(child);
			if (found != null)
				return found;
		}
		return null;
	}

	private void OnButtonPressed()
	{
		if (_item == null || _activatedThisOpen)
			return;

		_activatedThisOpen = true;

		if (_item is Weapon weapon)
		{
			if (weapon.MaxLevelReached() && weapon.Evolution != null)
			{
				Slot targetSlot = FindSlotForWeapon(weapon);
				Weapon evolved = weapon.Evolution;
				evolved.Slot = targetSlot;

				if (targetSlot != null)
				{
					targetSlot.Item = evolved;
				}

				Player player = FindPlayerInScene();
				if (player != null)
				{
					player.EquippedWeapon = evolved;
				}

				GD.Print($"Evolved {weapon.Title} into {evolved.Title} (Slot found: {targetSlot != null})");
			}
			else
			{
				GD.Print($"{weapon.Title}: {ResolveDescription(weapon)}");
				if (Upgrade != null && !weapon.MaxLevelReached())
					weapon.UpgradeItem(Upgrade);
				else
					weapon.UpgradeItem();
			}
		}
		else if (_item is PassiveItem passiveItem)
		{
			GD.Print($"{passiveItem.Title}: {ResolveDescription(passiveItem)} (Next Lvl {_item.Level + 1})");
			if (StatsUpgrade != null && !passiveItem.MaxLevelReached())
				passiveItem.UpgradeItem(StatsUpgrade);
			else
				passiveItem.UpgradeItem();
		}
		else
		{
			GD.Print($"Selected item: {_item.Title}");
			_item.Level += 1;
		}

		// Close the options menu
		if (GetParent() is Options optionsMenu)
		{
			optionsMenu.CloseOption();
		}
	}

	private string ResolveDescription(Item item)
	{
		if (Upgrade != null && !string.IsNullOrWhiteSpace(Upgrade.Description))
			return Upgrade.Description;

		if (StatsUpgrade != null)
			return GetStatsDescription(StatsUpgrade);

		int index = item.Level - 1;
		if (index >= 0)
		{
			if (item is Weapon weapon && index < weapon.Upgrades.Count && weapon.Upgrades[index] != null)
				return weapon.Upgrades[index].Description;

			if (item is PassiveItem passiveItem && index < passiveItem.Upgrades.Count && passiveItem.Upgrades[index] != null)
				return GetStatsDescription(passiveItem.Upgrades[index]);
		}

		return $"Unlock {item.Title}";
	}

	private string GetStatsDescription(Stats stats)
	{
		if (!string.IsNullOrWhiteSpace(stats.Description))
			return stats.Description;

		System.Collections.Generic.List<string> parts = new();

		if (stats.MaxHealth != 0) parts.Add($"+{stats.MaxHealth} Max Health");
		if (stats.Recovery != 0) parts.Add($"+{stats.Recovery} Recovery");
		if (stats.Armor != 0) parts.Add($"+{stats.Armor} Armor");
		if (stats.MovementSpeed != 0) parts.Add($"+{stats.MovementSpeed} Speed");
		if (stats.Might != 0) parts.Add($"+{stats.Might} Might");
		if (stats.Area != 0) parts.Add($"+{stats.Area} Area");
		if (stats.Magnet != 0) parts.Add($"+{stats.Magnet} Magnet");
		if (stats.Revival != 0) parts.Add($"+{stats.Revival} Revival");
		if (stats.Growth != 0) parts.Add($"+{stats.Growth} Growth");

		return parts.Count > 0 ? string.Join(", ", parts) : $"Upgrade {Item?.Title}";
	}
}