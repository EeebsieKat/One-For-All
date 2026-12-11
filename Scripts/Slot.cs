using Godot;

public partial class Slot : SlotBase
{
    private Timer _cooldownTimer;
    private TextureProgressBar _bgCooldownBar;
    private TextureProgressBar _iconCooldownBar;
    private Weapon _subscribedWeapon;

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

                // A weapon was removed from this slot: rebuild the player's
                // rendered weapon models so it no longer renders the removed one.
                Player clearPlayer = FindPlayer(this);
                clearPlayer?.RefreshWeaponModels();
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
        _cooldownTimer = GetNodeOrNull<Timer>("%Cooldown");
        _bgCooldownBar = GetNodeOrNull<TextureProgressBar>("TextureRect/BgCooldownBar");
        _iconCooldownBar = GetNodeOrNull<TextureProgressBar>("%IconSlot/IconCooldownBar");

        base._Ready(); // creates labels, connects signals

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

        base._ExitTree(); // guarded signal disconnects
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

    // --- Cooldown handling ---

    protected override void OnProcess(double delta)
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
            // Fire at this weapon's own assigned target (matches where its
            // rendered model instance is aiming); falls back to the shared
            // nearest enemy when no dedicated target exists.
            weapon.Activate(player, player.GetWeaponTarget(weapon), GetTree());
        }
    }
}
