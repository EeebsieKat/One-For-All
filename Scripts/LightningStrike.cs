using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class LightningStrike : Weapon
{
	[Export] public int ChainCount = 3;
	[Export] public float ChainRange = 6.0f;
	[Export] public float BoltDuration = 0.14f;
	[Export] public Color BoltColor = new Color(0.35f, 0.85f, 1.0f, 1.0f);

	private readonly RandomNumberGenerator _rng = new();

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (source == null || sceneTree == null || sceneTree.Paused)
			return;

		_rng.Randomize();
		Node parent = sceneTree.CurrentScene ?? (Node)source.GetParent();
		if (parent == null)
			return;

		List<Node3D> targets = CollectTargets(source, target, parent);
		if (targets.Count == 0)
			return;

		SoundManagert.Instance?.PlaySfx(Sound);

		Vector3 prevPoint = source.GlobalPosition + Vector3.Up * 0.8f;
		foreach (Node3D hitNode in targets)
		{
			if (!GodotObject.IsInstanceValid(hitNode))
				continue;

			Vector3 hitPoint = hitNode.GlobalPosition + Vector3.Up * 0.8f;
			SpawnBoltMesh(parent, prevPoint, hitPoint, BoltDuration, BoltColor);

			if (hitNode is Enemy enemy)
			{
				enemy.TakeDamage(Damage);
			}
			else if (hitNode.HasMethod("TakeDamage"))
			{
				hitNode.Call("TakeDamage", Damage);
			}

			prevPoint = hitPoint;
		}
	}

	private List<Node3D> CollectTargets(Node3D source, Node3D primaryTarget, Node searchRoot)
	{
		List<Node3D> result = new();
		HashSet<ulong> seen = new();

		if (primaryTarget != null && GodotObject.IsInstanceValid(primaryTarget))
		{
			result.Add(primaryTarget);
			seen.Add(primaryTarget.GetInstanceId());
		}

		List<Enemy> enemies = new();
		FindEnemiesRecursive(searchRoot, enemies);

		foreach (Enemy enemy in enemies)
		{
			if (result.Count >= Mathf.Max(1, ChainCount))
				break;
			if (enemy == null || !GodotObject.IsInstanceValid(enemy))
				continue;
			if (seen.Contains(enemy.GetInstanceId()))
				continue;

			float dist = enemy.GlobalPosition.DistanceTo(source.GlobalPosition);
			if (dist <= ChainRange)
			{
				result.Add(enemy);
				seen.Add(enemy.GetInstanceId());
			}
		}

		return result;
	}

	private static void FindEnemiesRecursive(Node node, List<Enemy> found)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Enemy enemy && GodotObject.IsInstanceValid(enemy))
				found.Add(enemy);

			FindEnemiesRecursive(child, found);
		}
	}

	private void SpawnBoltMesh(Node parent, Vector3 start, Vector3 end, float duration, Color color)
	{
		var immediate = new ImmediateMesh();
		var mat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = color
		};

		int segments = 6;
		immediate.SurfaceBegin(Mesh.PrimitiveType.LineStrip, mat);
		immediate.SurfaceAddVertex(start);

		for (int i = 1; i < segments; i++)
		{
			float t = (float)i / segments;
			Vector3 pt = start.Lerp(end, t);
			pt += new Vector3(
				_rng.RandfRange(-0.35f, 0.35f),
				_rng.RandfRange(-0.15f, 0.35f),
				_rng.RandfRange(-0.35f, 0.35f)
			);
			immediate.SurfaceAddVertex(pt);
		}

		immediate.SurfaceAddVertex(end);
		immediate.SurfaceEnd();

		var meshInstance = new MeshInstance3D
		{
			Mesh = immediate,
			TopLevel = true
		};
		parent.AddChild(meshInstance);

		SceneTreeTimer timer = parent.GetTree()?.CreateTimer(duration);
		if (timer != null)
		{
			timer.Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(meshInstance))
					meshInstance.QueueFree();
			};
		}
	}

    public override void UpgradeItem(Upgrade chosenUpgrade)
    {
        if (!IsUpgradable() || chosenUpgrade == null)
            return;

        Damage += chosenUpgrade.Damage;
        Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

        if (chosenUpgrade is LightningUpgrade boltUpgrade)
        {
            ChainCount = Mathf.Max(1, ChainCount + boltUpgrade.ChainCount);
            ChainRange = Mathf.Max(0.5f, ChainRange + boltUpgrade.ChainRange);
            BoltDuration = Mathf.Max(0.02f, BoltDuration + boltUpgrade.BoltDuration);
        }

        Level += 1;
    }
}