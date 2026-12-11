using Godot;

[GlobalClass]
public partial class SingleShot : Weapon
{
	private int _shotCounter = 0;

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		Shoot(source, target, sceneTree);
	}

	private void Shoot(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (source == null || target == null || sceneTree == null || sceneTree.Paused || ProjectileNode == null)
			return;

		if (!GodotObject.IsInstanceValid(source) || !GodotObject.IsInstanceValid(target))
			return;

		if (!source.IsInsideTree() || !target.IsInsideTree())
			return;

		Node sceneRoot = sceneTree.CurrentScene;
		if (sceneRoot == null || !sceneRoot.IsInsideTree())
			return;

		SoundManagert soundManager = ResolveSoundManager(sceneTree);
		soundManager?.PlaySfx(Sound);

		_shotCounter++;
		bool isPiercing = (_shotCounter % 5 == 0);

		Projectile projectile = ProjectileNode.Instantiate<Projectile>();

		sceneRoot.AddChild(projectile);
		projectile.GlobalPosition = source.GlobalPosition;
		projectile.Damage = Damage;
		projectile.Speed = Speed;
		projectile.Source = source;

		Vector3 toTarget = target.GlobalPosition - source.GlobalPosition;
		projectile.Direction = toTarget.LengthSquared() > 0.0001f ? toTarget.Normalized() : Vector3.Forward;

		// Every 5th shot will not destroy on hit (piercing)
		projectile.DestroyOnHit = !isPiercing;
	}

	private static SoundManagert ResolveSoundManager(SceneTree sceneTree)
	{
		Node root = sceneTree?.Root;
		if (root == null)
			return null;

		if (root.HasNode("SoundManagert"))
			return root.GetNodeOrNull<SoundManagert>("SoundManagert");

		if (root.HasNode("SoundManager"))
			return root.GetNodeOrNull<SoundManagert>("SoundManager");

		return sceneTree.CurrentScene?.FindChild("*SoundManager*", owned: false) as SoundManagert;
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (MaxLevelReached())
		{
			if (Evolution != null)
			{
				Slot targetSlot = Slot ?? FindSlotHoldingThis(Engine.GetMainLoop() as SceneTree);
				if (targetSlot != null)
				{
					Evolution.Slot = targetSlot;
					targetSlot.Item = Evolution;
					GD.Print($"Evolved {Title} into {Evolution.Title}!");
				}
				else
				{
					GD.PrintErr($"Cannot evolve {Title}: Slot reference is null.");
				}
			}
			return;
		}

		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

		if (chosenUpgrade is ProjectileUpgrade projUpgrade)
		{
			Speed += projUpgrade.Speed;
		}

		Level += 1;
	}

	private Slot FindSlotHoldingThis(SceneTree tree)
	{
		if (tree?.CurrentScene == null)
			return null;

		return FindSlotRecursive(tree.CurrentScene);
	}

	private Slot FindSlotRecursive(Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Slot slot && slot.Item == this)
				return slot;

			Slot found = FindSlotRecursive(child);
			if (found != null)
				return found;
		}
		return null;
	}
}