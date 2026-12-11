using Godot;

[GlobalClass]
public partial class Shotgun : Weapon
{
	[Export] public int PelletCount = 6;
	[Export] public float ConeSpreadDeg = 35.0f;
	[Export] public float SpeedJitterPercent = 0.15f;

	private readonly RandomNumberGenerator _rng = new();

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

		_rng.Randomize();
		SoundManagert.Instance?.PlaySfx(Sound);

		Vector3 baseDir = target.GlobalPosition - source.GlobalPosition;
		baseDir.Y = 0f;
		if (baseDir.LengthSquared() < 0.0001f)
			baseDir = -source.GlobalTransform.Basis.Z;
		baseDir = baseDir.Normalized();

		int count = Mathf.Max(1, PelletCount);
		float halfCone = ConeSpreadDeg * 0.5f;

		for (int i = 0; i < count; i++)
		{
			float offsetDeg = count == 1
				? 0f
				: Mathf.Lerp(-halfCone, halfCone, (float)i / (count - 1)) + _rng.RandfRange(-2.5f, 2.5f);

			Vector3 dir = baseDir.Rotated(Vector3.Up, Mathf.DegToRad(offsetDeg)).Normalized();

			if (ProjectileNode.Instantiate() is not Projectile projectile)
				continue;

			float speedScale = 1.0f + _rng.RandfRange(-SpeedJitterPercent, SpeedJitterPercent);

			parent.AddChild(projectile);

			projectile.GlobalPosition = source.GlobalPosition;
			projectile.Damage = Damage;
			projectile.Speed = Speed * speedScale;
			projectile.Source = source;
			projectile.Direction = dir;
		}
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

		if (chosenUpgrade is ShotgunUpgrade shotgunUpgrade)
		{
			Speed += shotgunUpgrade.Speed;
			PelletCount = Mathf.Max(1, PelletCount + shotgunUpgrade.PelletCount);
			ConeSpreadDeg = Mathf.Clamp(ConeSpreadDeg + shotgunUpgrade.ConeSpreadDeg, 0f, 360f);
		}

		Level += 1;
	}
}