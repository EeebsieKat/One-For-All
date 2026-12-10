using Godot;

public partial class Slot : PanelContainer
{
    private Item _item;
    private Timer _cooldownTimer;
    private TextureProgressBar _bgCooldownBar;
    private TextureProgressBar _iconCooldownBar;
    private Label _nameLabel;
    private Label _levelLabel;
    private Control _labelContainer;
    private Weapon _subscribedWeapon;
    private int _lastLevel = -1;

    [Export]
    public Item Item
    {
        get => _item;
        set
        {
            if (_item is Weapon previousWeapon && previousWeapon.Slot == this && previousWeapon != value)
            {
                previousWeapon.Slot = null;
            }

            _item = value;
            UpdateLabels();

            if (_item == null)
            {
                UnsubscribeLevelChanged();

                var emptyIcon = GetNodeOrNull<TextureRect>("%IconSlot");
                if (emptyIcon != null) emptyIcon.Texture = null;

                if (_cooldownTimer != null)
                    _cooldownTimer.Stop();

                SetCooldownValue(0.0);
                return;
            }

            var iconRect = GetNodeOrNull<TextureRect>("%IconSlot");
            if (iconRect != null) iconRect.Texture = _item.Icon;

            Player player = FindPlayer(this);

            if (_item is Weapon weapon)
            {
                weapon.Slot = this;
                SubscribeLevelChanged(weapon);
                SyncCooldownState(weapon);

                if (player != null)
                {
                    player.EquippedWeapon = weapon;
                }
            }
            else
            {
                UnsubscribeLevelChanged();

                if (_cooldownTimer != null)
                    _cooldownTimer.Stop();

                SetCooldownValue(0.0);
            }
        }
    }

    public override void _Ready()
    {
        ClipContents = false;

        _cooldownTimer = GetNodeOrNull<Timer>("%Cooldown");
        _bgCooldownBar = GetNodeOrNull<TextureProgressBar>("TextureRect/BgCooldownBar");
        _iconCooldownBar = GetNodeOrNull<TextureProgressBar>("%IconSlot/IconCooldownBar");

        EnsureLabels();
        UpdateLabels();

        ConfigureBar(_bgCooldownBar);
        ConfigureBar(_iconCooldownBar);

        if (_cooldownTimer != null)
        {
            _cooldownTimer.OneShot = false;
            _cooldownTimer.Timeout += OnCooldownTimeout;

            if (_item is Weapon weapon)
            {
                weapon.Slot = this;
                SubscribeLevelChanged(weapon);
                SyncCooldownState(weapon);
            }
            else
            {
                _cooldownTimer.Stop();
                SetCooldownValue(0.0);
            }
        }
        else if (_item is Weapon weapon)
        {
            weapon.Slot = this;
            SubscribeLevelChanged(weapon);
            SetCooldownValue(0.0);
        }
    }

    public override void _ExitTree()
    {
        UnsubscribeLevelChanged();

        if (_cooldownTimer != null)
            _cooldownTimer.Timeout -= OnCooldownTimeout;

        if (GetTree() != null)
            GetTree().ProcessFrame -= PositionLabels;
    }

    // --- Level changed subscription ---

    private void SubscribeLevelChanged(Weapon weapon)
    {
        if (_subscribedWeapon == weapon)
            return;

        UnsubscribeLevelChanged();

        _subscribedWeapon = weapon;

        if (_subscribedWeapon != null)
            _subscribedWeapon.LevelChanged += OnWeaponLevelChanged;
    }

    private void UnsubscribeLevelChanged()
    {
        if (_subscribedWeapon != null)
        {
            _subscribedWeapon.LevelChanged -= OnWeaponLevelChanged;
            _subscribedWeapon = null;
        }
    }

    private void OnWeaponLevelChanged()
    {
        UpdateLabels();
    }

    // --- Labels ---

    private void EnsureLabels()
    {
        if (_labelContainer == null)
        {
            _labelContainer = new Control
            {
                Name = "LabelContainer",
                TopLevel = true,
                MouseFilter = MouseFilterEnum.Ignore
            };
            AddChild(_labelContainer);
        }

        _nameLabel = GetNodeOrNull<Label>("%NameLabel") ?? _labelContainer.GetNodeOrNull<Label>("NameLabel");
        if (_nameLabel == null)
        {
            _nameLabel = new Label
            {
                Name = "NameLabel",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.Off,
                ClipText = false
            };
            _nameLabel.AddThemeFontSizeOverride("font_size", 22);
            _nameLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
            _nameLabel.AddThemeConstantOverride("outline_size", 8);
            _labelContainer.AddChild(_nameLabel);
        }

        _levelLabel = GetNodeOrNull<Label>("%LevelLabel") ?? _labelContainer.GetNodeOrNull<Label>("LevelLabel");
        if (_levelLabel == null)
        {
            _levelLabel = new Label
            {
                Name = "LevelLabel",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                MouseFilter = MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.Off,
                ClipText = false
            };
            _levelLabel.AddThemeFontSizeOverride("font_size", 18);
            _levelLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
            _levelLabel.AddThemeConstantOverride("outline_size", 8);
            _labelContainer.AddChild(_levelLabel);
        }

        Resized += PositionLabels;
        GetTree().ProcessFrame += PositionLabels;
        PositionLabels();
    }

    private void PositionLabels()
    {
        if (!IsInsideTree() || _labelContainer == null)
            return;

        _labelContainer.GlobalPosition = GlobalPosition;

        const float horizontalOffset = 40f;
        const float verticalOffset = -16f;
        float baseTop = (Size.Y > 0f ? Size.Y + 2f : 24f) + verticalOffset;

        if (_nameLabel != null)
        {
            float nameWidth = Mathf.Max(_nameLabel.Size.X, _nameLabel.GetMinimumSize().X);
            float nameX = (Size.X - nameWidth) * 0.5f + horizontalOffset;
            _nameLabel.Position = new Vector2(nameX, baseTop);
        }

        if (_levelLabel != null)
        {
            float levelWidth = Mathf.Max(_levelLabel.Size.X, _levelLabel.GetMinimumSize().X);
            float levelX = (Size.X - levelWidth) * 0.5f + horizontalOffset;
            float levelY = (_nameLabel != null && _nameLabel.Visible ? _nameLabel.Position.Y : baseTop) + 20f;
            _levelLabel.Position = new Vector2(levelX, levelY);
        }
    }

    private void UpdateLabels()
    {
        if (_nameLabel != null)
        {
            string title = _item?.Title;
            _nameLabel.Text = title ?? string.Empty;
            _nameLabel.Visible = !string.IsNullOrEmpty(title);
            _nameLabel.ResetSize();
        }

        if (_levelLabel != null)
        {
            if (_item == null)
            {
                _levelLabel.Text = string.Empty;
                _levelLabel.Visible = false;
                _lastLevel = -1;
            }
            else
            {
                int level = GetItemLevel(_item);
                _levelLabel.Text = $"Lv. {level}";
                _levelLabel.Visible = true;
                _lastLevel = level;
            }
            _levelLabel.ResetSize();
        }

        PositionLabels();
    }

    private static int GetItemLevel(Item item)
    {
        if (item is Weapon weapon)
            return Mathf.Max(1, weapon.Level);

        var prop = item.GetType().GetProperty("Level") ?? item.GetType().GetProperty("CurrentLevel");
        if (prop != null && prop.PropertyType == typeof(int))
        {
            return Mathf.Max(1, (int)prop.GetValue(item));
        }

        return 1;
    }

    // --- Cooldown handling ---

    private static bool HasCooldown(Weapon weapon) => weapon != null && weapon.Cooldown > 0f;

    private void SyncCooldownState(Weapon weapon)
    {
        if (!HasCooldown(weapon))
        {
            if (_cooldownTimer != null)
                _cooldownTimer.Stop();

            SetCooldownValue(0.0);
            return;
        }

        if (_cooldownTimer != null)
        {
            _cooldownTimer.WaitTime = Mathf.Max(0.05f, weapon.Cooldown);
            _cooldownTimer.Start();
        }
    }

    private void ConfigureBar(TextureProgressBar bar)
    {
        if (bar == null)
            return;

        bar.MinValue = 0;
        bar.MaxValue = 1;
        bar.Step = 0.001;
        bar.FillMode = (int)TextureProgressBar.FillModeEnum.CounterClockwise;
        bar.Value = 0;
        bar.Visible = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_item is Weapon weapon && !GetTree().Paused)
        {
            weapon.Update(delta);
        }
    }

    public override void _Process(double delta)
    {
        // Safety net: catches level changes that bypass the event
        // (e.g. external systems mutating weapon.Level directly).
        if (_item != null)
        {
            int level = GetItemLevel(_item);
            if (level != _lastLevel)
            {
                UpdateLabels();
                return; // UpdateLabels already set _lastLevel
            }
        }

        if (_cooldownTimer == null || _item is not Weapon weapon || !HasCooldown(weapon))
        {
            SetCooldownValue(0.0);
            return;
        }

        if (_cooldownTimer.IsStopped() || _cooldownTimer.WaitTime <= 0f)
        {
            SetCooldownValue(0.0);
            return;
        }

        double remainingRatio = Mathf.Clamp(_cooldownTimer.TimeLeft / _cooldownTimer.WaitTime, 0.0, 1.0);
        SetCooldownValue(remainingRatio > 0.001 ? remainingRatio : 0.0);
    }

    private void SetCooldownValue(double ratio)
    {
        bool showBar = _item is Weapon weapon && HasCooldown(weapon) && ratio > 0.001;
        double clampedValue = showBar ? ratio : 0.0;

        if (_bgCooldownBar != null)
        {
            _bgCooldownBar.Value = clampedValue;
            _bgCooldownBar.Visible = showBar;
        }

        if (_iconCooldownBar != null)
        {
            _iconCooldownBar.Value = clampedValue;
            _iconCooldownBar.Visible = showBar;
        }
    }

    private Player FindPlayer(Node node)
    {
        Node current = node;
        while (current != null)
        {
            if (current is Player p)
                return p;
            current = current.GetParent();
        }
        return null;
    }

    private void OnCooldownTimeout()
    {
        if (_item is not Weapon weapon)
            return;

        if (!HasCooldown(weapon))
        {
            if (_cooldownTimer != null)
                _cooldownTimer.Stop();
            SetCooldownValue(0.0);
            return;
        }

        if (_cooldownTimer != null)
            _cooldownTimer.WaitTime = Mathf.Max(0.05f, weapon.Cooldown);

        Player player = FindPlayer(this);
        if (player != null)
        {
            weapon.Activate(player, player.NearestEnemy, GetTree());
        }
    }
}