using Godot;
using System;

public partial class Player : CharacterBody3D
{
    public event Action Died;

    [Export] public float MovementSpeed = 4.1f;
    [Export] public float Acceleration = 25.0f;
    [Export] public float StopDistance = 0.3f;
    [Export] public float RayLength = 1000f;

    [Export] public float DashSpeed = 15.0f;
    [Export] public float DashDuration = 0.25f;
    [Export] public float DashCooldown = 1.5f;

    [Export] public bool ShowAreaVisualizer = true;
    [Export] public Color AreaVisualizerColor = new Color(0.2f, 0.85f, 1.0f, 0.55f);
    [Export] public float AreaVisualizerHeightOffset = 0.05f;

    [Export] public string BlendSpaceParameter = "parameters/blend_position";
    [Export] public float BlendSmoothing = 15.0f;

    [Export] public AudioStream DashSound;

    private AnimationTree _animTree;
    private AnimationPlayer _animPlayer;

    private MeshInstance3D _areaVisualizerMesh;
    private ImmediateMesh _areaImmediateMesh;
    private StandardMaterial3D _areaMaterial;
    private float _lastVisualizedArea = -1f;
    private bool _lastShowAreaVisualizer = false;

    private bool _isDead = false;
    public bool IsDead => _isDead;

    private bool _isDashing = false;
    private float _dashTimer = 0.0f;
    private float _dashCooldownTimer = 0.0f;
    private float _afterimageTimer = 0.0f;
    [Export] public float AfterimageInterval = 0.05f; // How often a ghost spawns during a dash
    private Vector3 _dashDirection = Vector3.Forward;

    [Export] public NodePath WeaponHolderPath;
    private Node3D _weaponHolder;
    private readonly System.Collections.Generic.List<Node3D> _weaponInstances = new();
    private readonly System.Collections.Generic.List<Node3D> _weaponTargets = new();
    private readonly System.Collections.Generic.List<Weapon> _instanceWeapons = new();
    private bool _rebuildingWeaponModels = false;

    private Weapon _equippedWeapon;
    [Export]
    public Weapon EquippedWeapon
    {
        get => _equippedWeapon;
        set
        {
            _equippedWeapon = value;
            UpdateWeaponModel();
        }
    }

    public Node3D NearestEnemy;
    public float NearestEnemyDistance = 8.0f;

    [Export] public float TargetRefreshInterval = 0.15f; // How often weapon targets are re-picked
    private float _targetRefreshTimer = 0f;
    private readonly System.Collections.Generic.List<Node3D> _sortedEnemies = new();

    public float Gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();

    private float _health = 100.0f;
    [Export]
    public float Health
    {
        get => _health;
        set
        {
            _health = Math.Clamp(value, 0f, _max_health);
            var hpBar = GetNodeOrNull<TextureProgressBar>("%HP");
            if (hpBar != null)
                hpBar.Value = _health;

            if (_health <= 0f && !_isDead)
            {
                HandleDeath();
            }
        }
    }
    private float _max_health = 100.0f;
    [Export]
    public float MaxHealth
    {
        get => _max_health;
        set
        {
            _max_health = Math.Max(value, 0f);
            var hpBar = GetNodeOrNull<TextureProgressBar>("%HP");
            if (hpBar != null)
                hpBar.MaxValue = _max_health;
            Health = _health;
        }
    }

    private float _recovery = 1f;
    [Export]
    public float Recovery
    {
        get => _recovery;
        set => _recovery = Math.Max(value, 0f);
    }

    private float _armor = 0f;
    [Export]
    public float Armor
    {
        get => _armor;
        set => _armor = Math.Max(value, 0f);
    }

    private float _might = 1f;
    [Export]
    public float Might
    {
        get => _might;
        set => _might = Math.Max(value, 0f);
    }

    private float _area = 0f;
    [Export]
    public float Area
    {
        get => _area;
        set => _area = Math.Max(value, 0f);
    }

    private float _magnet = 0f;
    [Export]
    public float Magnet
    {
        get => _magnet;
        set
        {
            _magnet = Math.Max(value, 0f);
            UpdateMagnetRadius();
        }
    }

    private float _growth = 1f;
    [Export]
    public float Growth
    {
        get => _growth;
        set => _growth = Math.Max(value, 0f);
    }

    private int _xp = 0;
    [Export]
    public int XP
    {
        get => _xp;
        set
        {
            _xp = Math.Max(0, value);
            var xpBar = GetNodeOrNull<TextureProgressBar>("%XP");
            if (xpBar != null)
            {
                xpBar.Value = _xp;
            }
        }
    }

    public int TotalXp = 0;

    private int _level = 1;
    [Export]
    public int Level
    {
        get => _level;
        set
        {
            _level = Math.Max(1, value);

            var levelLabel = GetNodeOrNull<Label>("%Level");
            if (levelLabel != null)
            {
                levelLabel.Text = "Lv " + _level;
            }

            var xpProgressBar = GetNodeOrNull<TextureProgressBar>("%XP");
            if (xpProgressBar != null)
            {
                if (_level >= 7)
                {
                    xpProgressBar.MaxValue = 40;
                }
                else if (_level >= 3)
                {
                    xpProgressBar.MaxValue = 20;
                }
            }

            var optionsNode = GetNodeOrNull<Options>("%Options");
            if (optionsNode != null)
            {
                optionsNode.ShowOption();
            }
        }
    }

    private int _gold = 0;
    [Export]
    public int Gold
    {
        get => _gold;
        set
        {
            int deltaGold = value - _gold;
            _gold = value;
            var goldLabel = GetNodeOrNull<Label>("%Gold");
            if (goldLabel != null)
            {
                goldLabel.Text = $"Gold : {_gold}";
            }
            if (deltaGold > 0 && GetTree()?.CurrentScene is GameScene gameScene)
            {
                gameScene.RecordGoldEarned(deltaGold);
            }
        }
    }

    public void GainGold(int amount)
    {
        Gold += amount;
    }

    public override void _Ready()
    {
        SetupAnimationTree();

        NearestEnemyDistance = 5.0f + _area;

        _magnet = 0f;
        UpdateMagnetRadius();

        var xpBar = GetNodeOrNull<TextureProgressBar>("%XP");
        if (xpBar != null)
        {
            xpBar.Value = _xp;
        }

        // Initialize DashBar value to 3.0 (leaving MaxValue as 10 in the editor)
        var dashBar = GetNodeOrNull<TextureProgressBar>("%DASH");
        if (dashBar != null)
        {
            dashBar.Value = 3.0f;
        }

        // 1. Ensure WeaponHolder exists FIRST before scanning slots
        if (!string.IsNullOrEmpty(WeaponHolderPath))
            _weaponHolder = GetNode<Node3D>(WeaponHolderPath);

        if (_weaponHolder == null)
        {
            _weaponHolder = new Node3D();
            _weaponHolder.Name = "WeaponHolder";
            AddChild(_weaponHolder);
        }

        // 2. Scan subtree for any slots containing pre-assigned weapons
        FindAndEquipFirstWeapon(this);
        UpdateWeaponModel();

        // 3. Create the area visualizer ring
        SetupAreaVisualizer();
    }

    private void SetupAnimationTree()
    {
        _animPlayer = GetNodeOrNull<AnimationPlayer>("PlayerModel/AnimationPlayer")
            ?? FindChild("AnimationPlayer", recursive: true, owned: false) as AnimationPlayer;

        _animTree = GetNodeOrNull<AnimationTree>("AnimationTree")
            ?? GetNodeOrNull<AnimationTree>("PlayerModel/AnimationTree")
            ?? FindChild("AnimationTree", recursive: true, owned: false) as AnimationTree;

        if (_animTree == null)
        {
            GD.PushWarning("Player: Could not find AnimationTree node.");
            return;
        }

        if (_animPlayer != null && _animTree.AnimPlayer.IsEmpty)
        {
            _animTree.AnimPlayer = _animTree.GetPathTo(_animPlayer);
        }

        _animTree.Active = true;
    }

    private void UpdateLocomotionBlend(float delta)
    {
        if (_animTree == null || !_animTree.Active)
            return;

        float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        float maxSpeed = Math.Max(0.01f, _isDashing ? DashSpeed : MovementSpeed);
        float targetBlend = Mathf.Clamp(horizontalSpeed / maxSpeed, 0.0f, 1.0f);

        float currentBlend = _animTree.Get(BlendSpaceParameter).AsSingle();
        float nextBlend = Mathf.Lerp(currentBlend, targetBlend, BlendSmoothing * delta);
        _animTree.Set(BlendSpaceParameter, nextBlend);
    }

    private bool FindAndEquipFirstWeapon(Node node)
    {
        // Collect ALL equipped weapons (one per Slot), keep the first as EquippedWeapon for compat
        _allWeapons.Clear();
        CollectWeaponsRecursive(this);

        if (_allWeapons.Count > 0)
        {
            _equippedWeapon = _allWeapons[0];
            return true;
        }
        return false;
    }

    private readonly System.Collections.Generic.List<Weapon> _allWeapons = new();

    private void CollectWeaponsRecursive(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Slot slot && slot.Item is Weapon weapon)
                _allWeapons.Add(weapon);
            CollectWeaponsRecursive(child);
        }
    }

    /// <summary>
    /// Re-scan all weapon slots and rebuild the rendered weapon models.
    /// Call this whenever a slot gains/loses/evolves a weapon so the player
    /// always renders one model instance per current weapon.
    /// </summary>
    public void RefreshWeaponModels()
    {
        UpdateWeaponModel();
    }

    /// <summary>
    /// The aim target assigned to a specific weapon's rendered instance.
    /// Falls back to the shared NearestEnemy when the weapon has no dedicated
    /// instance target (e.g. not yet rendered, or more weapons than enemies).
    /// Returns null when no valid target is inside the player's area radius -
    /// weapons must NOT fire at enemies outside the area.
    /// </summary>
    public Node3D GetWeaponTarget(Weapon weapon)
    {
        if (weapon == null)
            return null;

        Node3D candidate = null;

        int index = _instanceWeapons.IndexOf(weapon);
        if (index >= 0 && index < _weaponTargets.Count)
            candidate = _weaponTargets[index];

        if (!IsWithinWeaponRange(candidate))
            candidate = NearestEnemy; // fallback: shared nearest, if in range

        return IsWithinWeaponRange(candidate) ? candidate : null;
    }

    /// <summary>True when the target exists and is inside the player's area radius.</summary>
    private bool IsWithinWeaponRange(Node3D target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target))
            return false;

        Vector3 offset = target.GlobalPosition - GlobalPosition;
        float distSq = offset.X * offset.X + offset.Z * offset.Z;
        float radius = GetEffectiveAreaRadius();
        return distSq <= radius * radius;
    }

    private void UpdateWeaponModel()
    {
        // Guard against recursion: the EquippedWeapon setter calls this method,
        // and re-scanning slots below touches EquippedWeapon again indirectly
        // via Slot's Item setter.
        if (_rebuildingWeaponModels)
            return;
        _rebuildingWeaponModels = true;
        try
        {
            // Re-scan slots so the model list always matches the CURRENT weapons,
            // including mid-game pickups and evolutions (not just the _Ready snapshot).
            FindAndEquipFirstWeapon(this);

            foreach (var inst in _weaponInstances)
            {
                if (inst != null)
                    inst.QueueFree();
            }
            _weaponInstances.Clear();
            _weaponTargets.Clear();
            _instanceWeapons.Clear();

            // Build one instance per equipped weapon, each with its own aim target
            if (_weaponHolder != null && _allWeapons.Count > 0)
            {
                foreach (var weapon in _allWeapons)
                {
                    if (weapon?.Model == null)
                        continue;
                    var inst = weapon.Model.Instantiate<Node3D>();
                    if (inst != null)
                    {
                        _weaponHolder.AddChild(inst);
                        _weaponInstances.Add(inst);
                        _instanceWeapons.Add(weapon);
                        _weaponTargets.Add(null);
                    }
                }
            }

            // Backwards compat: if EquippedWeapon was set directly (not via slot scan), still render it
            if (_weaponInstances.Count == 0 && _equippedWeapon?.Model != null && _weaponHolder != null)
            {
                var inst = _equippedWeapon.Model.Instantiate<Node3D>();
                if (inst != null)
                {
                    _weaponHolder.AddChild(inst);
                    _weaponInstances.Add(inst);
                    _instanceWeapons.Add(_equippedWeapon);
                    _weaponTargets.Add(null);
                }
            }
        }
        finally
        {
            _rebuildingWeaponModels = false;
        }
    }

    private void UpdateMagnetRadius()
    {
        var magnetShape = GetNodeOrNull<CollisionShape3D>("%Magnet");
        if (magnetShape?.Shape is SphereShape3D sphere)
        {
            sphere.Radius = 3.0f + _magnet;
        }
        else if (magnetShape?.Shape is CylinderShape3D cylinder)
        {
            cylinder.Radius = 3.0f + _magnet;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_isDead)
            return;

        float deltaFloat = (float)delta;

        UpdateAreaVisualizer();

        // Update cooldown timers and refill the dash bar from 0 up to 3
        if (_dashCooldownTimer > 0)
        {
            _dashCooldownTimer = Mathf.Max(0.0f, _dashCooldownTimer - deltaFloat);

            var dashBar = GetNodeOrNull<TextureProgressBar>("%DASH");
            if (dashBar != null)
            {
                // Calculate progress percentage, then scale it to reach 3.0 at full charge
                float progress = 1.0f - (_dashCooldownTimer / DashCooldown);
                dashBar.Value = progress * 3.0f;
            }
        }

        // --- Dash Logic ---
        if (_isDashing)
        {
            _dashTimer -= deltaFloat;
            _afterimageTimer -= deltaFloat;

            // Spawn afterimages periodically during dash
            if (_afterimageTimer <= 0)
            {
                _afterimageTimer = AfterimageInterval;
                SpawnAfterimage();
            }

            if (_dashTimer <= 0)
            {
                _isDashing = false;
            }
            else
            {
                // Maintain dash velocity in the locked dash direction
                Velocity = new Vector3(_dashDirection.X * DashSpeed, Velocity.Y, _dashDirection.Z * DashSpeed);
                MoveAndSlide();
                UpdateLocomotionBlend(deltaFloat);
                return; // Skip normal movement while dashing
            }
        }

        // Trigger dash input
        if (Input.IsActionJustPressed("dash") && _dashCooldownTimer <= 0 && !_isDashing)
        {
            StartDash();
        }

        Vector3 velocity = Velocity;

        // Apply gravity when in the air
        if (!IsOnFloor())
            velocity.Y -= Gravity * deltaFloat;

        // --- Mouse-follow movement ---
        Vector3 target = GetMouseGroundPoint();
        Vector3 direction = target - GlobalPosition;
        direction.Y = 0;

        Vector3 targetVelocity = Vector3.Zero;

        if (direction.Length() > StopDistance)
        {
            targetVelocity = direction.Normalized() * MovementSpeed;

            // Face the direction of travel
            float targetAngle = Mathf.Atan2(direction.X, direction.Z);
            Rotation = new Vector3(
                Rotation.X,
                Mathf.LerpAngle(Rotation.Y, targetAngle, 10f * deltaFloat),
                Rotation.Z);
        }

        float t = 1f - Mathf.Exp(-Acceleration / MovementSpeed * deltaFloat);
        velocity.X = Mathf.Lerp(velocity.X, targetVelocity.X, t);
        velocity.Z = Mathf.Lerp(velocity.Z, targetVelocity.Z, t);

        // --- Nearest enemy / destructable tracking ---
        if (NearestEnemy != null && GodotObject.IsInstanceValid(NearestEnemy))
        {
            if (NearestEnemy is Enemy enemyTarget)
            {
                NearestEnemyDistance = enemyTarget.Separation;
            }
            else if (NearestEnemy is Destructable destructableTarget)
            {
                NearestEnemyDistance = destructableTarget.Separation;
            }
        }
        else
        {
            NearestEnemy = null;
            NearestEnemyDistance = 8.0f + _area;
        }

        // --- Weapon target refresh (cheap: only every TargetRefreshInterval seconds) ---
        _targetRefreshTimer -= deltaFloat;
        if (_targetRefreshTimer <= 0f)
        {
            _targetRefreshTimer = TargetRefreshInterval;
            RefreshWeaponTargets();
        }

        // --- Smooth weapon positioning and rotation (Lerp), one instance per weapon ---
        int weaponCount = _weaponInstances.Count;
        for (int i = 0; i < weaponCount; i++)
        {
            var weaponInst = _weaponInstances[i];
            if (weaponInst == null || !GodotObject.IsInstanceValid(weaponInst))
                continue;

            Node3D targetNode = _weaponTargets[i];
            if (targetNode != null && GodotObject.IsInstanceValid(targetNode))
            {
                Vector3 dirToTarget = targetNode.GlobalPosition - GlobalPosition;
                dirToTarget.Y = 0;

                if (dirToTarget.LengthSquared() > 0.001f)
                {
                    dirToTarget = dirToTarget.Normalized();

                    Vector3 targetWeaponPos = GlobalPosition + (dirToTarget * 0.5f);
                    weaponInst.GlobalPosition = weaponInst.GlobalPosition.Lerp(targetWeaponPos, 20f * deltaFloat);

                    Transform3D oldTransform = weaponInst.GlobalTransform;
                    weaponInst.LookAt(targetNode.GlobalPosition, Vector3.Up);
                    Transform3D desiredTransform = weaponInst.GlobalTransform;
                    weaponInst.GlobalTransform = oldTransform.InterpolateWith(desiredTransform, 20f * deltaFloat);
                }
            }
            else
            {
                Vector3 forward = -Transform.Basis.Z.Normalized();
                Vector3 targetWeaponPos = GlobalPosition + (forward * 0.5f);
                weaponInst.GlobalPosition = weaponInst.GlobalPosition.Lerp(targetWeaponPos, 20f * deltaFloat);

                Transform3D oldTransform = weaponInst.GlobalTransform;
                weaponInst.GlobalTransform = GlobalTransform;
                Transform3D desiredTransform = weaponInst.GlobalTransform;
                weaponInst.GlobalTransform = oldTransform.InterpolateWith(desiredTransform, 20f * deltaFloat);
            }
        }

        Velocity = velocity;
        MoveAndSlide();
        UpdateLocomotionBlend(deltaFloat);

        // Check XP updates continuously during physics processing
        CheckXp();

        if (_recovery > 0f && _health < _max_health)
        {
            Health += _recovery * deltaFloat;
        }
    }

    private void StartDash()
    {
        _isDashing = true;
        _dashTimer = DashDuration;
        _dashCooldownTimer = DashCooldown; // Start 1.5s countdown
        _afterimageTimer = 0f;

        SoundManagert.Instance?.PlayLoudSfx(DashSound);

        // Instantly drop the bar to 0 when the dash begins
        var dashBar = GetNodeOrNull<TextureProgressBar>("%DASH");
        if (dashBar != null)
        {
            dashBar.Value = 0.0f;
        }

        Vector3 forwardDir = Transform.Basis.Z;
        forwardDir.Y = 0;
        _dashDirection = forwardDir.Normalized();
    }

    private void SpawnAfterimage()
    {
        CreateAfterimageRecursive(this);
    }

    private void CreateAfterimageRecursive(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is MeshInstance3D mesh && mesh.IsInsideTree() && GetTree().CurrentScene != null)
            {
                MeshInstance3D ghost = new MeshInstance3D();
                ghost.Mesh = mesh.Mesh;
                ghost.GlobalTransform = mesh.GlobalTransform;

                GetTree().CurrentScene.AddChild(ghost);

                StandardMaterial3D mat = mesh.GetActiveMaterial(0) as StandardMaterial3D;
                if (mat != null)
                {
                    mat = (StandardMaterial3D)mat.Duplicate();
                    mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    mat.AlbedoColor = new Color(0.4f, 0.8f, 1.0f, 0.6f);
                    ghost.SetSurfaceOverrideMaterial(0, mat);

                    var tween = CreateTween();
                    tween.TweenProperty(mat, "albedo_color:a", 0.0f, 0.3f);
                    tween.TweenCallback(Callable.From(() => ghost.QueueFree()));
                }
                else
                {
                    ghost.QueueFree();
                }
            }
            CreateAfterimageRecursive(child);
        }
    }

    private void RefreshWeaponTargets()
    {
        int needed = _weaponInstances.Count;
        if (needed == 0)
            return;

        // Reset all targets first
        for (int i = 0; i < _weaponTargets.Count; i++)
            _weaponTargets[i] = null;

        var tree = GetTree();
        if (tree == null)
            return;

        // Slot 1 falls back to the existing NearestEnemy when it's already tracked
        if (NearestEnemy != null && GodotObject.IsInstanceValid(NearestEnemy))
            _weaponTargets[0] = NearestEnemy;

        var nodes = tree.GetNodesInGroup("Enemy"); // your group name, capital E
        int nodeCount = nodes.Count;

        int k = Mathf.Min(needed, nodeCount);
        if (k == 0)
            return;

        Vector3 origin = GlobalPosition;

        // Only enemies INSIDE the player's area radius are valid weapon targets.
        // Weapons must not fire (or aim) at anything outside the area ring.
        float radiusSq = GetEffectiveAreaRadius();
        radiusSq *= radiusSq;

        // Partial selection of the k nearest, worst-first ordering, no sort, no alloc
        _sortedEnemies.Clear();
        float worstDist = float.MaxValue;

        foreach (var node in nodes)
        {
            if (node is not Node3D n3 || !GodotObject.IsInstanceValid(n3))
                continue;

            Vector3 offset = n3.GlobalPosition - origin;
            float distSq = offset.X * offset.X + offset.Z * offset.Z;

            if (distSq > radiusSq)
                continue; // outside the player's area: not a valid target

            if (_sortedEnemies.Count < k)
            {
                int insertIdx = 0;
                while (insertIdx < _sortedEnemies.Count)
                {
                    Vector3 eo = _sortedEnemies[insertIdx].GlobalPosition - origin;
                    if (distSq > (eo.X * eo.X + eo.Z * eo.Z))
                        break;
                    insertIdx++;
                }
                _sortedEnemies.Insert(insertIdx, n3);
                if (_sortedEnemies.Count == k)
                    worstDist = XzDistSq(_sortedEnemies[0], origin);
            }
            else if (distSq < worstDist)
            {
                _sortedEnemies.RemoveAt(0);
                int insertIdx = 0;
                while (insertIdx < _sortedEnemies.Count)
                {
                    Vector3 eo = _sortedEnemies[insertIdx].GlobalPosition - origin;
                    if (distSq > (eo.X * eo.X + eo.Z * eo.Z))
                        break;
                    insertIdx++;
                }
                _sortedEnemies.Insert(insertIdx, n3);
                worstDist = XzDistSq(_sortedEnemies[0], origin);
            }
        }

        // Assign: nearest -> slot 1, 2nd nearest -> slot 2, etc.
        // List is worst-first, so read from the end. NOTE: bounded by
        // _sortedEnemies.Count, NOT nodeCount/k - after the area-radius
        // filter, _sortedEnemies may hold fewer entries than k (fewer
        // enemies inside the ring than weapons), and reading past its end
        // throws ArgumentOutOfRangeException.
        int assignable = Mathf.Min(_sortedEnemies.Count, needed);
        for (int i = 0; i < assignable; i++)
        {
            _weaponTargets[i] = _sortedEnemies[_sortedEnemies.Count - 1 - i];
        }

        // More weapons than enemies: leftovers aim at the shared nearest enemy
        // so every rendered weapon still points (and fires) at something valid.
        if (NearestEnemy != null && GodotObject.IsInstanceValid(NearestEnemy))
        {
            for (int i = 0; i < _weaponTargets.Count; i++)
            {
                if (_weaponTargets[i] == null)
                    _weaponTargets[i] = NearestEnemy;
            }
        }
    }

    private static float XzDistSq(Node3D n, Vector3 origin)
    {
        Vector3 o = n.GlobalPosition - origin;
        return o.X * o.X + o.Z * o.Z;
    }

    private Vector3 GetMouseGroundPoint()
    {
        Camera3D camera = GetViewport().GetCamera3D();
        if (camera == null)
            return GlobalPosition;

        Vector2 mouse = GetViewport().GetMousePosition();

        Vector3 from = camera.ProjectRayOrigin(mouse);
        Vector3 to = from + camera.ProjectRayNormal(mouse) * RayLength;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, to);
        query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };

        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);

        return hit.Count > 0 ? hit["position"].AsVector3() : GlobalPosition;
    }

    public void TakeDamage(float amount)
    {
        if (_isDashing || _isDead) return;

        Health -= Math.Max(amount - _armor, 0);

        PlayHitFlash();

        if (Health <= 0 && !_isDead)
        {
            HandleDeath();
        }
    }

    private void HandleDeath()
    {
        if (_isDead)
            return;

        _isDead = true;
        _isDashing = false;
        Velocity = Vector3.Zero;

        var collisionShape = GetNodeOrNull<CollisionShape3D>("%Collision");
        if (collisionShape != null)
            collisionShape.SetDeferred("disabled", true);

        if (_animTree != null && _animTree.Active)
        {
            _animTree.Set(BlendSpaceParameter, 0.0f);
        }

        GD.Print("Player Died!");
        Died?.Invoke();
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

    public void GainXp(int amount)
    {
        int gainedXp = Mathf.RoundToInt(amount * _growth);
        XP += gainedXp;
        TotalXp += gainedXp;

        CheckXp();
    }

    public void CheckXp()
    {
        var xpProgressBar = GetNodeOrNull<TextureProgressBar>("%XP");
        if (xpProgressBar == null || xpProgressBar.MaxValue <= 0)
            return;

        while (_xp >= xpProgressBar.MaxValue)
        {
            int overflow = _xp - (int)xpProgressBar.MaxValue;
            XP = overflow;
            Level += 1;
        }
    }

    private void _on_self_damage_body_entered(Node3D body)
    {
        if (body is Enemy enemy)
        {
            TakeDamage(enemy.Damage);
        }
    }

    public void _on_timer_timeout()
    {
        var collisionShape = GetNode<CollisionShape3D>("%Collision");

        collisionShape.SetDeferred("disabled", true);
        collisionShape.SetDeferred("disabled", false);
    }

    private void _on_magnet_area_entered(Area3D area)
    {
        if (area is Pickups pickup)
        {
            pickup.Follow(this);
        }
    }

    private void SetupAreaVisualizer()
    {
        _areaImmediateMesh = new ImmediateMesh();

        _areaMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = AreaVisualizerColor
        };

        _areaVisualizerMesh = new MeshInstance3D
        {
            Name = "AreaVisualizer",
            Mesh = _areaImmediateMesh,
            MaterialOverride = _areaMaterial,
            TopLevel = true, // Keeps radius unscaled even if the player node is scaled
            Visible = ShowAreaVisualizer
        };

        AddChild(_areaVisualizerMesh);
        RebuildAreaRingMesh(GetEffectiveAreaRadius());
        _lastVisualizedArea = _area;
        _lastShowAreaVisualizer = ShowAreaVisualizer;
    }

    private float GetEffectiveAreaRadius()
    {
        // Matches how NearestEnemyDistance uses 5.0f + _area; adjust base radius if your Area stat is a direct radius
        return Math.Max(0.1f, 8.0f + _area);
    }

    private void UpdateAreaVisualizer()
    {
        if (_areaVisualizerMesh == null) return;

        if (_lastShowAreaVisualizer != ShowAreaVisualizer)
        {
            _areaVisualizerMesh.Visible = ShowAreaVisualizer;
            _lastShowAreaVisualizer = ShowAreaVisualizer;
        }

        if (!ShowAreaVisualizer) return;

        _areaVisualizerMesh.GlobalPosition = new Vector3(
            GlobalPosition.X,
            GlobalPosition.Y + AreaVisualizerHeightOffset,
            GlobalPosition.Z
        );

        if (!Mathf.IsEqualApprox(_lastVisualizedArea, _area))
        {
            RebuildAreaRingMesh(GetEffectiveAreaRadius());
            _lastVisualizedArea = _area;
        }
    }

    private void RebuildAreaRingMesh(float radius, float thickness = 0.08f, int segments = 64)
    {
        _areaImmediateMesh.ClearSurfaces();
        _areaImmediateMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, _areaMaterial);

        float innerRadius = Math.Max(0.01f, radius - thickness * 0.5f);
        float outerRadius = radius + thickness * 0.5f;

        for (int i = 0; i < segments; i++)
        {
            float angle0 = (float)(i * Math.Tau / segments);
            float angle1 = (float)((i + 1) * Math.Tau / segments);

            float cos0 = Mathf.Cos(angle0);
            float sin0 = Mathf.Sin(angle0);
            float cos1 = Mathf.Cos(angle1);
            float sin1 = Mathf.Sin(angle1);

            Vector3 inner0 = new Vector3(cos0 * innerRadius, 0f, sin0 * innerRadius);
            Vector3 outer0 = new Vector3(cos0 * outerRadius, 0f, sin0 * outerRadius);
            Vector3 outer1 = new Vector3(cos1 * outerRadius, 0f, sin1 * outerRadius);
            Vector3 inner1 = new Vector3(cos1 * innerRadius, 0f, sin1 * innerRadius);

            // First triangle
            _areaImmediateMesh.SurfaceSetNormal(Vector3.Up);
            _areaImmediateMesh.SurfaceAddVertex(inner0);
            _areaImmediateMesh.SurfaceAddVertex(outer0);
            _areaImmediateMesh.SurfaceAddVertex(outer1);

            // Second triangle
            _areaImmediateMesh.SurfaceSetNormal(Vector3.Up);
            _areaImmediateMesh.SurfaceAddVertex(inner0);
            _areaImmediateMesh.SurfaceAddVertex(outer1);
            _areaImmediateMesh.SurfaceAddVertex(inner1);
        }

        _areaImmediateMesh.SurfaceEnd();
    }

    public void OpenChest()
    {
        var chest = GetNodeOrNull<Chest>("UI/Chest")
            ?? GetTree()?.CurrentScene?.FindChild("Chest", owned: false) as Chest;

        if (chest != null)
        {
            chest.Open();
        }
        else
        {
            GD.PushWarning("Player.OpenChest: Could not find Chest node.");
        }
    }
}