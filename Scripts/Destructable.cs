using Godot;
using Godot.Collections;

public partial class Destructable : Node3D
{
	public float Separation { get; private set; }

	[Export]
	public Array<PickupResource> Drops = new();

	private static readonly PackedScene DropNodeScene = GD.Load<PackedScene>("res://Scenes/Pickups.tscn");

	private float _health = 10f;
	[Export]
	public float Health
	{
		get => _health;
		set
		{
			_health = value;
			if (_health < 0f)
			{
				DropItem();
			}
		}
	}

	private Player _playerReference;

	public override void _Ready()
	{
		_playerReference = GetTree()?.CurrentScene?.FindChild("Player", owned: false) as Player;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_playerReference == null || !GodotObject.IsInstanceValid(_playerReference))
		{
			_playerReference = GetTree()?.CurrentScene?.FindChild("Player", owned: false) as Player;
			if (_playerReference == null)
				return;
		}

		Separation = GlobalPosition.DistanceTo(_playerReference.GlobalPosition);

		if (Separation < _playerReference.NearestEnemyDistance)
		{
			_playerReference.NearestEnemy = this;
		}
	}

	private void DropItem()
	{
		if (Drops != null && Drops.Count > 0 && DropNodeScene != null)
		{
			int randomIndex = GD.RandRange(0, Drops.Count - 1);
			PickupResource selectedDrop = Drops[randomIndex];

			Node3D pickupInstance = DropNodeScene.Instantiate<Node3D>();
			if (pickupInstance is Pickups pickupScript)
			{
				pickupScript.Type = selectedDrop;
				pickupScript._playerReference = _playerReference;
				pickupScript.SpawnPosition = GlobalPosition;
			}

			GetTree()?.CurrentScene?.CallDeferred("add_child", pickupInstance);
		}

		QueueFree();
	}

	public void TakeDamage(float amount = 1f)
	{
		Health -= amount;
		PlayHitFlash();
	}

	private void PlayHitFlash()
	{
		TweenAlbedoRecursive(this, new Color(3.0f, 0.25f, 0.25f), Colors.White, 0.2f);
	}

	private void TweenAlbedoRecursive(Node node, Color flashColor, Color normalColor, float duration)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is MeshInstance3D mesh)
			{
				StandardMaterial3D mat = mesh.GetActiveMaterial(0) as StandardMaterial3D;
				if (mat != null)
				{
					mat = (StandardMaterial3D)mat.Duplicate();
					mesh.SetSurfaceOverrideMaterial(0, mat);

					var tween = CreateTween();
					tween.BindNode(this);
					tween.TweenProperty(mat, "albedo_color", flashColor, 0.2f);
					tween.Chain().TweenProperty(mat, "albedo_color", normalColor, 0.2f);
				}
			}

			TweenAlbedoRecursive(child, flashColor, normalColor, duration);
		}
	}
}