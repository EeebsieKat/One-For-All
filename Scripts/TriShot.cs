using Godot;

[GlobalClass]
public partial class TriShot : Weapon
{
	[Export] public float SpreadAngleDeg = 15.0f;

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (source == null || target == null || sceneTree == null || sceneTree.Paused || ProjectileNode == null)
			return;

		if (!GodotObject.IsInstanceValid(source) || !GodotObject.IsInstanceValid(target))
			return;

		if (!source.IsInsideTree() || !target.IsInsideTree())
			return;

		Node parent = sceneTree.CurrentScene ?? (Node)source.GetParent();
		if (parent == null || !parent.IsInsideTree())
			return;

		SoundManagert.Instance?.PlaySfx(Sound);

		Vector3 baseDir = target.GlobalPosition - source.GlobalPosition;
		baseDir.Y = 0f;
		if (baseDir.LengthSquared() < 0.0001f)
			baseDir = -source.GlobalTransform.Basis.Z;
		baseDir = baseDir.Normalized();

		float[] angles = { -SpreadAngleDeg, 0f, SpreadAngleDeg };
		foreach (float angleDeg in angles)
		{
			Vector3 dir = baseDir.Rotated(Vector3.Up, Mathf.DegToRad(angleDeg)).Normalized();
			SpawnProjectile(source, dir, parent);
		}
	}

	private void SpawnProjectile(Node3D source, Vector3 direction, Node parent)
	{
		if (ProjectileNode.Instantiate() is not Projectile projectile)
			return;

		parent.AddChild(projectile);

		projectile.GlobalPosition = source.GlobalPosition;
		projectile.Damage = Damage;
		projectile.Speed = Speed;
		projectile.Source = source;
		projectile.Direction = direction;
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

		if (chosenUpgrade is TriShotUpgrade triUpgrade)
		{
			Speed += triUpgrade.Speed;
			SpreadAngleDeg = Mathf.Max(0f, SpreadAngleDeg + triUpgrade.SpreadAngleDeg);
		}

		Level += 1;
	}
}