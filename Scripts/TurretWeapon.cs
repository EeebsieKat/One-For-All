using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class TurretWeapon : Weapon
{
	[Export] public int MaxTurrets = 2;
	[Export] public float TurretLifetime = 8.0f;
	[Export] public float FireInterval = 0.75f;
	[Export] public float AttackRange = 12.0f;
	[Export] public float PlaceOffset = 1.5f;
	[Export] public PackedScene TurretModel;

	private readonly List<TurretUnit> _activeTurrets = new();

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (source == null || sceneTree == null || sceneTree.Paused || ProjectileNode == null)
			return;

		if (!source.IsInsideTree())
			return;

		Node parent = sceneTree.CurrentScene ?? (Node)source.GetParent();
		if (parent == null || !parent.IsInsideTree())
			return;

		EnforceTurretCap();
		SoundManagert.Instance?.PlaySfx(Sound);

		Vector3 spawnPos = CalculateSpawnPosition(source, target);
		TurretUnit turret = CreateTurret(source);

		parent.AddChild(turret);
		turret.TopLevel = true;
		turret.GlobalPosition = spawnPos;

		_activeTurrets.Add(turret);
	}

	private TurretUnit CreateTurret(Node3D source)
	{
		return new TurretUnit
		{
			ProjectileScene = ProjectileNode,
			TurretModelScene = TurretModel ?? Model,
			Damage = Damage,
			ProjectileSpeed = Speed,
			FireInterval = FireInterval,
			AttackRange = AttackRange,
			Lifetime = TurretLifetime,
			OwnerSource = source
		};
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

		if (chosenUpgrade is TurretUpgrade turretUpgrade)
		{
			Speed += turretUpgrade.Speed;
			MaxTurrets = Mathf.Max(1, MaxTurrets + turretUpgrade.MaxTurrets);
			TurretLifetime = Mathf.Max(0.5f, TurretLifetime + turretUpgrade.TurretLifetime);
			FireInterval = Mathf.Max(0.05f, FireInterval + turretUpgrade.FireInterval);
			AttackRange = Mathf.Max(1.0f, AttackRange + turretUpgrade.AttackRange);
		}

		Level += 1;
	}

	private void EnforceTurretCap()
	{
		for (int i = _activeTurrets.Count - 1; i >= 0; i--)
		{
			if (!GodotObject.IsInstanceValid(_activeTurrets[i]))
				_activeTurrets.RemoveAt(i);
		}

		int maxAllowed = Mathf.Max(1, MaxTurrets);
		while (_activeTurrets.Count >= maxAllowed)
		{
			TurretUnit oldest = _activeTurrets[0];
			_activeTurrets.RemoveAt(0);
			if (GodotObject.IsInstanceValid(oldest))
				oldest.QueueFree();
		}
	}

	private Vector3 CalculateSpawnPosition(Node3D source, Node3D target)
	{
		Vector3 offset = new(PlaceOffset, 0f, 0f);

		if (source.IsInsideTree() && target != null && GodotObject.IsInstanceValid(target) && target.IsInsideTree())
		{
			Vector3 toTarget = target.GlobalPosition - source.GlobalPosition;
			toTarget.Y = 0f;
			if (toTarget.LengthSquared() > 0.001f)
				offset = toTarget.Normalized() * PlaceOffset;
		}

		return source.GlobalPosition + offset;
	}

	private TurretUnit CreateTurret(Node3D source, Vector3 spawnPos)
	{
		return new TurretUnit
		{
			GlobalPosition = spawnPos,
			TopLevel = true,
			ProjectileScene = ProjectileNode,
			TurretModelScene = TurretModel ?? Model,
			Damage = Damage,
			ProjectileSpeed = Speed,
			FireInterval = FireInterval,
			AttackRange = AttackRange,
			Lifetime = TurretLifetime,
			OwnerSource = source
		};
	}

	public partial class TurretUnit : Node3D
	{
		public PackedScene ProjectileScene;
		public PackedScene TurretModelScene;
		public float Damage = 10f;
		public float ProjectileSpeed = 14f;
		public float FireInterval = 0.75f;
		public float AttackRange = 12f;
		public float Lifetime = 8f;
		public Node3D OwnerSource;

		private float _fireTimer = 0f;
		private float _age = 0f;

		public override void _Ready()
		{
			if (TurretModelScene?.Instantiate() is Node3D customModel)
			{
				AddChild(customModel);
				return;
			}

			AddChild(new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.45f, Height = 0.6f },
				Position = new Vector3(0f, 0.3f, 0f)
			});
		}

		public override void _Process(double delta)
		{
			if (!IsInsideTree())
				return;

			float dt = (float)delta;
			_age += dt;
			if (_age >= Lifetime)
			{
				QueueFree();
				return;
			}

			_fireTimer -= dt;
			if (_fireTimer > 0f)
				return;

			Enemy nearest = FindNearestEnemy();
			if (nearest == null)
				return;

			_fireTimer = FireInterval;
			FireAt(nearest);
		}

		private Enemy FindNearestEnemy()
		{
			Node root = GetTree()?.CurrentScene;
			if (root == null || !root.IsInsideTree())
				return null;

			Enemy best = null;
			float bestDistSq = AttackRange * AttackRange;
			FindNearestRecursive(root, ref best, ref bestDistSq);
			return best;
		}

		private void FindNearestRecursive(Node node, ref Enemy best, ref float bestDistSq)
		{
			foreach (Node child in node.GetChildren())
			{
				if (child is Enemy enemy && GodotObject.IsInstanceValid(enemy) && enemy.IsInsideTree())
				{
					float dSq = GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
					if (dSq <= bestDistSq)
					{
						bestDistSq = dSq;
						best = enemy;
					}
				}

				FindNearestRecursive(child, ref best, ref bestDistSq);
			}
		}

		private void FireAt(Enemy enemy)
		{
			if (!IsInsideTree() || enemy == null || !GodotObject.IsInstanceValid(enemy) || !enemy.IsInsideTree())
				return;

			Node sceneRoot = GetTree()?.CurrentScene;
			if (sceneRoot == null || !sceneRoot.IsInsideTree())
				return;

			if (ProjectileScene?.Instantiate() is not Projectile proj)
				return;

			Vector3 origin = GlobalPosition + Vector3.Up * 0.6f;
			Vector3 toEnemy = enemy.GlobalPosition + Vector3.Up * 0.5f - origin;
			Vector3 dir = toEnemy.LengthSquared() > 0.0001f ? toEnemy.Normalized() : Vector3.Forward;

			sceneRoot.AddChild(proj);
			proj.GlobalPosition = origin;
			proj.Damage = Damage;
			proj.Speed = ProjectileSpeed;
			proj.Source = (OwnerSource != null && GodotObject.IsInstanceValid(OwnerSource)) ? OwnerSource : this;
			proj.Direction = dir;
		}
	}
}