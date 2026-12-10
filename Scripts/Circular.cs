using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class Circular : Weapon
{
	[Export] public float AngularSpeed = 120.0f;
	[Export] public float Radius = 3.0f;
	[Export] public float HeightOffset = 1.0f;
	[Export] public int Amount = 1;
	[Export] public bool SpinOrbiters = true;
	[Export] public float OrbiterSpinSpeed = 360.0f;

	private readonly List<Projectile> _orbiters = new();
	private float _angle;
	private Node3D _cachedSource;
	private bool _isEvolving;

	public void Reset()
	{
		for (int i = _orbiters.Count - 1; i >= 0; i--)
		{
			Projectile proj = _orbiters[i];
			if (IsAlive(proj))
			{
				proj.Hide();
				proj.QueueFree();
			}
		}
		_orbiters.Clear();
	}

	private static bool IsAlive(GodotObject obj) =>
		obj != null && GodotObject.IsInstanceValid(obj) && !obj.IsQueuedForDeletion();

	public bool AddToPlayer(Node3D source)
	{
		if (!IsAlive(source) || !source.IsInsideTree() || ProjectileNode == null)
			return false;

		Node parent = source.GetTree()?.CurrentScene ?? source.GetParent();
		if (!IsAlive(parent))
			return false;

		if (ProjectileNode.Instantiate() is not Projectile projectile)
			return false;

		_cachedSource = source;

		projectile.Speed = 0.0f;
		projectile.Damage = Damage;
		projectile.Source = source;
		projectile.DestroyOnHit = false;
		projectile.Spin = SpinOrbiters;
		projectile.SpinSpeed = OrbiterSpinSpeed;
		projectile.GlobalPosition = CalculateOrbitPosition(source.GlobalPosition, _orbiters.Count, Mathf.Max(1, Amount));

		parent.AddChild(projectile);
		_orbiters.Add(projectile);
		return true;
	}

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (_isEvolving || sceneTree == null || sceneTree.Paused)
			return;

		Node3D resolved = IsAlive(source) ? source : ResolveSource();
		if (!IsAlive(resolved) || !resolved.IsInsideTree())
			return;

		_cachedSource = resolved;
		SyncOrbiterCount(resolved);
	}

	private Node3D ResolveSource()
{
	if (IsAlive(_cachedSource) && _cachedSource.IsInsideTree())
		return _cachedSource;

	_cachedSource = null;

	// 1. Check ancestors of Slot first
	for (Node current = Slot; IsAlive(current); current = current.GetParent())
	{
		if (current is Node3D node3D && (current is Player || current.Name.ToString().Contains("Player")))
		{
			_cachedSource = node3D;
			return _cachedSource;
		}
	}

	// 2. Fallback to current scene ("player" group first, then *Player* node)
	if (Engine.GetMainLoop() is SceneTree tree && IsAlive(tree.CurrentScene))
	{
		if (tree.GetFirstNodeInGroup("player") is Node3D groupedPlayer && groupedPlayer.IsInsideTree())
		{
			_cachedSource = groupedPlayer;
			return _cachedSource;
		}

		if (tree.CurrentScene.FindChild("*Player*", owned: false) is Node3D namedPlayer && namedPlayer.IsInsideTree())
		{
			_cachedSource = namedPlayer;
			return _cachedSource;
		}
	}

	return null;
}

	private void SyncOrbiterCount(Node3D source)
	{
		int targetCount = Mathf.Clamp(Amount, 0, 64);

		// 1. Remove invalid entries
		for (int i = _orbiters.Count - 1; i >= 0; i--)
		{
			if (!IsAlive(_orbiters[i]))
				_orbiters.RemoveAt(i);
		}

		// 2. Trim excess (bounded for-loop, cannot hang)
		for (int i = _orbiters.Count - 1; i >= targetCount; i--)
		{
			Projectile extra = _orbiters[i];
			_orbiters.RemoveAt(i);
			if (IsAlive(extra))
			{
				extra.Hide();
				extra.QueueFree();
			}
		}

		// 3. Spawn missing (aborts immediately if AddToPlayer fails)
		int missing = targetCount - _orbiters.Count;
		for (int i = 0; i < missing; i++)
		{
			if (!AddToPlayer(source))
				break;
		}
	}

	public override void Update(double delta)
	{
		if (_isEvolving)
			return;

		Node3D source = ResolveSource();
		if (!IsAlive(source) || !source.IsInsideTree())
		{
			if (_orbiters.Count > 0)
				Reset();
			return;
		}

		if (_orbiters.Count != Amount)
			SyncOrbiterCount(source);

		int count = _orbiters.Count;
		if (count == 0)
			return;

		_angle = Mathf.Wrap(_angle + AngularSpeed * (float)delta, 0.0f, 360.0f);
		Vector3 center = source.GlobalPosition;

		for (int i = count - 1; i >= 0; i--)
		{
			Projectile proj = _orbiters[i];
			if (!IsAlive(proj))
			{
				_orbiters.RemoveAt(i);
				continue;
			}

			if (proj.IsInsideTree())
			{
				proj.GlobalPosition = CalculateOrbitPosition(center, i, count);
				if (!proj.Visible)
					proj.Show();
			}
		}
	}

	private Vector3 CalculateOrbitPosition(Vector3 center, int index, int total)
	{
		float totalRad = Mathf.DegToRad(_angle + index * (360.0f / Mathf.Max(1, total)));
		return center + new Vector3(
			Radius * Mathf.Cos(totalRad),
			HeightOffset,
			Radius * Mathf.Sin(totalRad)
		);
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (MaxLevelReached())
		{
			if (Evolution != null && !_isEvolving && IsAlive(Slot))
			{
				_isEvolving = true;
				Reset();

				Weapon evolved = Evolution.Duplicate() as Weapon ?? Evolution;
				evolved.Slot = Slot;
				Slot.Item = evolved;
			}
			return;
		}

		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown += chosenUpgrade.Cooldown;

		if (chosenUpgrade is CircularUpgrade circularUpgrade)
		{
			AngularSpeed += circularUpgrade.AngularSpeed;
			Amount += circularUpgrade.Amount;
			Radius += circularUpgrade.Radius;
		}

		Level += 1;

		Node3D source = ResolveSource();
		if (IsAlive(source) && source.IsInsideTree())
			SyncOrbiterCount(source);

		// Push updated stats once on upgrade instead of every frame
		for (int i = 0; i < _orbiters.Count; i++)
		{
			Projectile proj = _orbiters[i];
			if (IsAlive(proj))
			{
				proj.Damage = Damage;
				proj.Spin = SpinOrbiters;
				proj.SpinSpeed = OrbiterSpinSpeed;
			}
		}
	}
}