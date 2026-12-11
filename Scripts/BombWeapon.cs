using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class BombWeapon : Weapon
{
	[Export] public float FuseTime = 1.2f;
	[Export] public float ExplosionRadius = 4.0f;
	[Export] public float ThrowDistance = 4.5f;
	[Export] public float ArcHeight = 2.5f;

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (source == null || sceneTree == null || sceneTree.Paused)
			return;

		Node parent = sceneTree.CurrentScene ?? (Node)source.GetParent();
		if (parent == null)
			return;

		SoundManagert.Instance?.PlaySfx(Sound);

		Vector3 startPos = source.GlobalPosition + Vector3.Up * 0.5f;
		Vector3 endPos;

		if (target != null && GodotObject.IsInstanceValid(target))
		{
			endPos = target.GlobalPosition;
			endPos.Y = source.GlobalPosition.Y;
		}
		else
		{
			Vector3 forward = -source.GlobalTransform.Basis.Z;
			forward.Y = 0f;
			if (forward.LengthSquared() < 0.0001f)
				forward = Vector3.Forward;
			endPos = source.GlobalPosition + forward.Normalized() * ThrowDistance;
		}

		SpawnBomb(parent, startPos, endPos, Damage, FuseTime, ExplosionRadius, ArcHeight);
	}

	private static void SpawnBomb(
		Node parent,
		Vector3 startPos,
		Vector3 endPos,
		float damage,
		float fuseTime,
		float radius,
		float arcHeight)
	{
		var bombRoot = new Node3D
		{
			GlobalPosition = startPos,
			TopLevel = true
		};

		var mesh = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f }
		};
		bombRoot.AddChild(mesh);
		parent.AddChild(bombRoot);

		SceneTree tree = parent.GetTree();
		if (tree == null)
			return;

		Tween tween = tree.CreateTween();
		tween.SetParallel(false);

		// Horizontal travel + fuse delay
		tween.TweenProperty(bombRoot, "global_position:x", endPos.X, fuseTime);
		tween.Parallel().TweenProperty(bombRoot, "global_position:z", endPos.Z, fuseTime);

		// Simple arc up and back down
		float half = fuseTime * 0.5f;
		var arcTween = tree.CreateTween();
		arcTween.TweenProperty(bombRoot, "global_position:y", endPos.Y + arcHeight, half)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);
		arcTween.TweenProperty(bombRoot, "global_position:y", endPos.Y + 0.25f, half)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.In);

		tween.TweenCallback(Callable.From(() =>
		{
			if (!GodotObject.IsInstanceValid(bombRoot))
				return;

			Detonate(parent, bombRoot.GlobalPosition, damage, radius);
			bombRoot.QueueFree();
		}));
	}

	private static void Detonate(Node parent, Vector3 center, float damage, float radius)
	{
		List<Node3D> candidates = new();
		CollectDamageablesRecursive(parent, candidates);

		foreach (Node3D node in candidates)
		{
			if (!GodotObject.IsInstanceValid(node))
				continue;

			if (node.GlobalPosition.DistanceTo(center) <= radius)
			{
				if (node is Enemy enemy)
					enemy.TakeDamage(damage);
				else if (node is Destructable destructable)
					destructable.TakeDamage(damage);
			}
		}

		// Quick visual blast ring
		var blast = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = radius, Height = radius * 0.4f },
			GlobalPosition = center,
			TopLevel = true
		};
		var mat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			AlbedoColor = new Color(1.0f, 0.45f, 0.1f, 0.55f)
		};
		blast.MaterialOverride = mat;
		parent.AddChild(blast);

		SceneTreeTimer timer = parent.GetTree()?.CreateTimer(0.18f);
		if (timer != null)
		{
			timer.Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(blast))
					blast.QueueFree();
			};
		}
	}

	private static void CollectDamageablesRecursive(Node node, List<Node3D> list)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Enemy || child is Destructable)
			{
				if (child is Node3D n3d)
					list.Add(n3d);
			}
			CollectDamageablesRecursive(child, list);
		}
	}

    public override void UpgradeItem(Upgrade chosenUpgrade)
    {
        if (!IsUpgradable() || chosenUpgrade == null)
            return;

        Damage += chosenUpgrade.Damage;
        Cooldown = Mathf.Max(MinCooldown, Cooldown + chosenUpgrade.Cooldown);

        if (chosenUpgrade is BombUpgrade bombUpgrade)
        {
            FuseTime = Mathf.Max(0.1f, FuseTime + bombUpgrade.FuseTime);
            ExplosionRadius = Mathf.Max(0.5f, ExplosionRadius + bombUpgrade.ExplosionRadius);
            ThrowDistance = Mathf.Max(0.5f, ThrowDistance + bombUpgrade.ThrowDistance);
        }

        Level += 1;
    }
}