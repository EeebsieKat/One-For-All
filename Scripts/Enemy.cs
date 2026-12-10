using Godot;

public partial class Enemy : CharacterBody3D
{
	[Export] public Player PlayerReference;
	[Export] public float Speed = 4.0f;
	[Export] public float TurnSpeed = 10.0f;
	[Export] public float KnockbackStrength = 5.0f;
	[Export] public float MaxSeparation = 100.0f;
	[Export] public AudioStream DefaultHitSound;
	[Export] public string WalkAnimationName = "walk";
	[Export] public string RunAnimationName = "run";

	private static readonly PackedScene PickupsScene = GD.Load<PackedScene>("res://Scenes/Pickups.tscn");
	private static readonly PickupResource BossChestDrop = GD.Load<PickupResource>("res://Resources/Items/Chests/BossChest.tres");

	public Vector3 Knockback
	{
		get => knockback;
		set => knockback = value;
	}

	public float Separation { get; private set; }
	public float Damage;
	public float Health { get; private set; } = float.PositiveInfinity;

	public float Gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();

	private static readonly ShaderMaterial EliteOverlayMat = GD.Load<ShaderMaterial>("res://Resources/EnemyMat.tres");

	private static readonly PackedScene DamagePopupScene = GD.Load<PackedScene>("res://Scenes/Damage.tscn");

	private AnimationPlayer _animPlayer;
	private string _activeAnimName;

	private float _strengthMultiplier = 1.0f;
	public float StrengthMultiplier
	{
		get => _strengthMultiplier;
		set
		{
			_strengthMultiplier = Mathf.Max(0.01f, value);
			_eliteStatsApplied = false;
			_bossStatsApplied = false;

			if (type != null)
			{
				_baseDamage = type.Damage * _strengthMultiplier;
				_baseHealth = type.Health * _strengthMultiplier;

				Damage = _baseDamage;
				Health = _baseHealth;
			}

			ApplyRoleStats();
			ApplyRoleVisuals();
		}
	}

	private float _baseSpeed;
	private float _baseDamage;
	private float _baseHealth;
	private bool _eliteStatsApplied = false;
	private bool _bossStatsApplied = false;

	private bool _isBoss = false;
	[Export]
	public bool IsBoss
	{
		get => _isBoss;
		set
		{
			_isBoss = value;
			ApplyRoleStats();
			ApplyRoleVisuals();
		}
	}

	private bool elite = false;
	public bool Elite
	{
		get => elite;
		set
		{
			elite = value;
			ApplyRoleStats();
			ApplyRoleVisuals();
		}
	}

	private EnemyType type;
	public EnemyType Type
	{
		get => type;
		set
		{
			type = value;
			_eliteStatsApplied = false;
			_bossStatsApplied = false;
			_animPlayer = null;
			_activeAnimName = null;

			if (type != null)
			{
				_baseDamage = type.Damage * _strengthMultiplier;
				_baseHealth = type.Health * _strengthMultiplier;
				_baseSpeed = Speed;

				Damage = _baseDamage;
				Health = _baseHealth;

				if (type.ModelScene != null)
				{
					foreach (Node child in GetChildren())
						if (child is Node3D && child is not CollisionShape3D)
							child.QueueFree();

					Node3D modelInstance = type.ModelScene.Instantiate<Node3D>();
					AddChild(modelInstance);
					_animPlayer = FindFirstAnimationPlayer(modelInstance);
				}
			}
			else
			{
				_baseSpeed = Speed;
			}

			ApplyRoleStats();
			ApplyRoleVisuals();
		}
	}

	private Vector3 direction;
	private Vector3 knockback = Vector3.Zero;

	public override void _Ready()
	{
		_animPlayer ??= FindFirstAnimationPlayer(this);
		UpdateMovementAnimation();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (PlayerReference == null) return;

		CheckSeparation();
		KnockbackUpdate(delta);
	}

	private void CheckSeparation()
	{
		float separation = GlobalPosition.DistanceTo(PlayerReference.GlobalPosition);
		Separation = separation;

		if (separation >= MaxSeparation && !elite && !_isBoss)
			QueueFree();

		if (separation < PlayerReference.NearestEnemyDistance)
			PlayerReference.NearestEnemy = this;
	}

	private void KnockbackUpdate(double delta)
	{
		Vector3 offset = PlayerReference.GlobalPosition - GlobalPosition;
		offset.Y = 0;
		direction = offset.Normalized();

		Vector3 velocity = Velocity;

		if (!IsOnFloor())
			velocity.Y -= Gravity * (float)delta;

		velocity.X = direction.X * Speed;
		velocity.Z = direction.Z * Speed;

		knockback = knockback.MoveToward(Vector3.Zero, 1.0f);
		velocity += knockback;

		Velocity = velocity;
		MoveAndSlide();
		ApplyKnockbackToColliders();

		if (direction != Vector3.Zero)
		{
			float targetAngle = Mathf.Atan2(direction.X, direction.Z) + Mathf.Pi;
			Rotation = new Vector3(
				Rotation.X,
				Mathf.LerpAngle(Rotation.Y, targetAngle, TurnSpeed * (float)delta),
				Rotation.Z
			);
		}
	}

	private bool _isDead = false;

	public void TakeDamage(float amount)
	{
		if (_isDead)
			return;

		Health -= amount;

		AudioStream hitSfx = Type?.HitSound ?? DefaultHitSound;
		SoundManagert.Instance?.PlayLoudSfx(hitSfx);

		DamagePopup(amount);
		PlayHitFlash();

		if (Health <= 0)
		{
			_isDead = true;
			if (GetTree()?.CurrentScene is GameScene gameScene)
			{
				gameScene.NotifyEnemyDefeated(this);
			}
			DropItem();
		}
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
					tween.TweenProperty(mat, "albedo_color", flashColor, 0.05f);
					tween.Chain().TweenProperty(mat, "albedo_color", normalColor, duration);
				}
			}
			TweenAlbedoRecursive(child, flashColor, normalColor, duration);
		}
	}

	private void DamagePopup(float amount)
	{
		Node3D popup = DamagePopupScene.Instantiate<Node3D>();

		if (popup is Label3D label3D)
		{
			label3D.Text = amount.ToString();
		}
		else
		{
			var labelNode = popup.GetNodeOrNull<Label3D>("Label3D");
			if (labelNode != null)
			{
				labelNode.Text = amount.ToString();
			}
			else
			{
				var regularLabel = popup.GetNodeOrNull<Label>("Label");
				if (regularLabel != null)
				{
					regularLabel.Text = amount.ToString();
				}
			}
		}

		GetTree().CurrentScene.AddChild(popup);
		popup.GlobalPosition = GlobalPosition + new Vector3(0, 1.5f, 0);
	}

	private void ApplyKnockbackToColliders()
	{
		for (int i = 0; i < GetSlideCollisionCount(); i++)
		{
			if (GetSlideCollision(i).GetCollider() is Enemy otherEnemy)
			{
				otherEnemy.knockback =
					(otherEnemy.GlobalPosition - GlobalPosition).Normalized() * KnockbackStrength;
			}
		}
	}

	private void ApplyRoleStats()
	{
		if (_baseSpeed <= 0f)
			_baseSpeed = Speed;

		if (_isBoss)
		{
			if (_bossStatsApplied)
				return;

			if (type != null)
			{
				Health = _baseHealth * 8.0f;
				Damage = _baseDamage * 8.0f;
			}

			// Faster than elites (1.5x)
			Speed = _baseSpeed * 1.75f;
			_bossStatsApplied = true;
			_eliteStatsApplied = false;
			return;
		}

		if (_bossStatsApplied)
		{
			if (type != null)
			{
				Health = _baseHealth;
				Damage = _baseDamage;
			}
			Speed = _baseSpeed;
			_bossStatsApplied = false;
		}

		if (!elite)
		{
			if (_eliteStatsApplied)
			{
				if (type != null)
				{
					Health = _baseHealth;
					Damage = _baseDamage;
				}
				Speed = _baseSpeed;
				_eliteStatsApplied = false;
			}
			return;
		}

		if (_eliteStatsApplied)
			return;

		if (type != null)
		{
			Health = _baseHealth * 2.2f;
			Damage = _baseDamage * 2.2f;
		}

		Speed = _baseSpeed * 1.5f;
		_eliteStatsApplied = true;
	}

	public void DropItem()
	{
		if (Type == null || Type.Drops == null || Type.Drops.Count == 0)
		{
			QueueFree();
			return;
		}

		PickupResource selectedDrop;
		if ((elite || _isBoss) && BossChestDrop != null)
		{
			selectedDrop = BossChestDrop;
		}
		else
		{
			int randomIndex = GD.RandRange(0, Type.Drops.Count - 1);
			selectedDrop = Type.Drops[randomIndex];
		}

		Node3D pickupInstance = PickupsScene.Instantiate<Node3D>();

		if (pickupInstance is Pickups pickupScript)
		{
			pickupScript.Type = selectedDrop;
			pickupScript._playerReference = PlayerReference;
			pickupScript.SpawnPosition = GlobalPosition;
		}

		GetTree().CurrentScene.CallDeferred("add_child", pickupInstance);
		QueueFree();
	}

	private void ApplyRoleVisuals()
	{
		if (_isBoss)
		{
			Scale = new Vector3(8.0f, 8.0f, 8.0f);
			SetOverlayRecursive(this, null);
			UpdateMovementAnimation();
			return;
		}

		if (!elite)
		{
			Scale = Vector3.One;
			SetOverlayRecursive(this, null);
			UpdateMovementAnimation();
			return;
		}

		Scale = new Vector3(1.5f, 1.5f, 1.5f);
		SetOverlayRecursive(this, EliteOverlayMat);
		UpdateMovementAnimation();
	}

	private void UpdateMovementAnimation()
	{
		_animPlayer ??= FindFirstAnimationPlayer(this);
		if (_animPlayer == null)
			return;

		string desiredAnim = (_isBoss || elite) ? RunAnimationName : WalkAnimationName;
		string resolvedAnim = ResolveAnimationName(_animPlayer, desiredAnim);

		if (string.IsNullOrEmpty(resolvedAnim))
			return;

		if (_activeAnimName == resolvedAnim && _animPlayer.CurrentAnimation == resolvedAnim && _animPlayer.IsPlaying())
			return;

		_activeAnimName = resolvedAnim;
		_animPlayer.Play(resolvedAnim);
	}

	private static string ResolveAnimationName(AnimationPlayer player, string preferred)
	{
		if (player.HasAnimation(preferred))
			return preferred;

		// Handles imported glTF/FBX library prefixes like "mixamo_com/Walk" or "Armature/Run"
		foreach (string animName in player.GetAnimationList())
		{
			string leafName = animName.Contains('/')
				? animName[(animName.LastIndexOf('/') + 1)..]
				: animName;

			if (leafName.Equals(preferred, System.StringComparison.OrdinalIgnoreCase))
				return animName;
		}

		return null;
	}

	private static AnimationPlayer FindFirstAnimationPlayer(Node root)
	{
		if (root == null)
			return null;

		if (root is AnimationPlayer player)
			return player;

		foreach (Node child in root.GetChildren())
		{
			AnimationPlayer found = FindFirstAnimationPlayer(child);
			if (found != null)
				return found;
		}

		return null;
	}

	private void SetOverlayRecursive(Node node, ShaderMaterial baseOverlay)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is MeshInstance3D mesh)
			{
				if (baseOverlay == null)
				{
					mesh.MaterialOverlay = null;
				}
				else
				{
					ShaderMaterial maskMat = (ShaderMaterial)baseOverlay.Duplicate(true);
					if (maskMat.NextPass is ShaderMaterial outlineMat)
					{
						outlineMat.SetShaderParameter("center_offset", mesh.GetAabb().GetCenter());
					}
					mesh.MaterialOverlay = maskMat;
				}
			}
			SetOverlayRecursive(child, baseOverlay);
		}
	}
}