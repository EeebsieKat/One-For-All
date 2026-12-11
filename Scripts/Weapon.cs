using Godot;
using Godot.Collections;
using System;

[GlobalClass]
public partial class Weapon : Item
{
	[Export] public PackedScene Model;

	[Export] public float Damage;
	[Export] public float Cooldown;
	[Export] public float Speed;

	// Attack-speed upgrades subtract from Cooldown; never let it reach 0 or below,
	// otherwise HasCooldown() in Slot.cs fails and the weapon permanently stops firing.
	// 0.05s matches the timer floor already used in Slot.cs (Mathf.Max(0.05f, ...)).
	public const float MinCooldown = 0.05f;

	[Export] public PackedScene ProjectileNode { get; set; }

	[Export] public Array<Upgrade> Upgrades = new();

	[Export] public Weapon Evolution;

	[Export] public AudioStream Sound { get; set; }

	public Slot Slot { get; set; }

	public event Action LevelChanged;

	public void LevelUp()
	{
		Level++;
		LevelChanged?.Invoke();
	}

	public Weapon()
	{
		ProjectileNode = GD.Load<PackedScene>("res://Scenes/Projectile.tscn");
	}

	public virtual void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (target == null)
			return;
	}

	public override bool IsUpgradable()
	{
		return !MaxLevelReached() && Upgrades.Count > 0;
	}

	public override bool MaxLevelReached()
	{
		// MaxLevel alone is not enough: Upgrades may run out before MaxLevel is
		// reached (e.g. 5 entries with MaxLevel = 10, or MaxLevel = 0 = unlimited).
		// Without this check the chest/level-up UI keeps offering phantom upgrades
		// that silently do nothing when accepted.
		return base.MaxLevelReached() || Level - 1 >= Upgrades.Count;
	}

	public virtual void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (chosenUpgrade == null || !IsUpgradable())
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

		Level += 1;
		LevelChanged?.Invoke();
	}

	public override void UpgradeItem()
	{
		if (!IsUpgradable() || Upgrades.Count == 0)
			return;

		int index = Level - 1;
		if (index < 0 || index >= Upgrades.Count || Upgrades[index] == null)
			return;

		UpgradeItem(Upgrades[index]);
	}

	public virtual void Update(double delta)
	{
	}
}