using Godot;
using Godot.Collections;
using System.Collections.Generic;
using System.Reflection;

public partial class Chest : NinePatchRect
{
    [Export] public AudioStream OpenSound;
    [Export] public float NewItemChance = 0.35f;
    [Export] public Array<Weapon> UnlockableWeapons = new();
    [Export] public Array<PassiveItem> UnlockablePassives = new();

    private AnimatedSprite2D _chest;
    private Button _openButton;
    private Button _closeButton;
    private Options _options;
    private Control _rewards;

    private readonly RandomNumberGenerator _rng = new();
    private bool _grantedNewWeaponThisChest = false;
    private bool _grantedNewPassiveThisChest = false;

    private sealed class PendingReward
    {
        public Item Upgrade;          // upgrade to apply on accept
        public Weapon WeaponCopy;     // new weapon to give on accept
        public Slot WeaponSlot;
        public PassiveItem PassiveCopy;
        public Control PassiveSlot;
        public Gold Gold;
        public string DisplayName = "";
        public bool Decided;
    }

    private readonly PendingReward[] _pending = new PendingReward[5];

    public override void _Ready()
    {
        _rng.Randomize();

        ProcessMode = ProcessModeEnum.Always;

        _chest = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        _openButton = GetNodeOrNull<Button>("Open");
        _closeButton = GetNodeOrNull<Button>("Close");
        _options = GetNodeOrNull<Options>("%Options");
        _rewards = GetNodeOrNull<Control>("Rewards");

        if (_chest != null)
            _chest.ProcessMode = ProcessModeEnum.Always;

        Hide();
        if (_openButton != null) _openButton.Show();
        if (_closeButton != null) _closeButton.Hide();
    }

    public void Open()
    {
        ClearReward();
        if (_chest != null)
        {
            _chest.Visible = true;
            _chest.Play("idle_boss_chest");
        }
        GetTree().Paused = true;
        Show();
        if (_openButton != null) _openButton.Show();
        if (_closeButton != null) _closeButton.Hide();
    }

    public async void _on_open_pressed()
    {
        if (_openButton != null)
            _openButton.Disabled = true;

        SoundManagert.Instance?.PlaySfx(OpenSound);

        if (_chest != null)
        {
            _chest.Play("open_boss_chest");
            await ToSignal(_chest, AnimatedSprite2D.SignalName.AnimationFinished);
        }

        if (_openButton != null)
        {
            _openButton.Hide();
            _openButton.Disabled = false;
        }
        if (_closeButton != null) _closeButton.Show();

        SetReward();
    }

    public void _on_close_pressed()
    {
        Hide();
        GetTree().Paused = false;
    }

    private void SetReward()
    {
        ClearReward();
        _grantedNewWeaponThisChest = false;
        _grantedNewPassiveThisChest = false;

        Player player = ResolvePlayerTyped();
        HashSet<Item> offeredUpgrades = new();
        System.Collections.Generic.Dictionary<Item, int> upgradeLevelOffsets = new();

        float chance = _rng.Randf();
        int start, end;
        if (chance < 0.5f)      { start = 2; end = 3; GD.Print("rare"); }
        else if (chance < 0.75f) { start = 1; end = 4; GD.Print("epic"); }
        else                     { start = 0; end = 5; GD.Print("legendary"); }

        for (int index = start; index < end; index++)
        {
            PendingReward pending = BuildPendingReward(player, offeredUpgrades, upgradeLevelOffsets);
            _pending[index] = pending;
            ShowPendingReward(index, pending);
        }
    }

    /// <summary>Decides what this reward slot COULD give, without applying anything yet.</summary>
    private PendingReward BuildPendingReward(
        Player player,
        HashSet<Item> offeredUpgrades = null,
        System.Collections.Generic.Dictionary<Item, int> upgradeLevelOffsets = null)
    {
        // --- Attempt: brand new weapon / passive ---
        if (player != null && _rng.Randf() < NewItemChance)
        {
            List<Slot> weaponSlots = new();
            List<Control> passiveSlots = new();
            HashSet<string> ownedTitles = new();

            CollectSlotsAndOwnedItems(player, weaponSlots, passiveSlots, ownedTitles);
            if (player.EquippedWeapon != null && !string.IsNullOrEmpty(player.EquippedWeapon.Title))
                ownedTitles.Add(player.EquippedWeapon.Title);

            bool canGiveWeapon = !_grantedNewWeaponThisChest && FindFreeWeaponSlot(weaponSlots) != null;
            bool canGivePassive = !_grantedNewPassiveThisChest && FindFreePassiveSlot(passiveSlots) != null;

            List<Weapon> availableWeapons = new();
            if (canGiveWeapon && UnlockableWeapons != null)
            {
                foreach (Weapon w in UnlockableWeapons)
                {
                    if (w != null && !ownedTitles.Contains(w.Title))
                        availableWeapons.Add(w);
                }
            }

            List<PassiveItem> availablePassives = new();
            if (canGivePassive && UnlockablePassives != null)
            {
                foreach (PassiveItem p in UnlockablePassives)
                {
                    if (p != null && !ownedTitles.Contains(p.Title))
                        availablePassives.Add(p);
                }
            }

            bool pickWeapon = availableWeapons.Count > 0 && (availablePassives.Count == 0 || _rng.Randf() < 0.5f);
            bool pickPassive = !pickWeapon && availablePassives.Count > 0;

            if (pickWeapon)
            {
                Slot freeSlot = FindFreeWeaponSlot(weaponSlots);
                Weapon chosen = availableWeapons[_rng.RandiRange(0, availableWeapons.Count - 1)];
                Weapon copy = chosen.Duplicate(true) as Weapon ?? chosen;

                _grantedNewWeaponThisChest = true; // reserve: don't offer two of the same new item
                return new PendingReward
                {
                    WeaponCopy = copy,
                    WeaponSlot = freeSlot,
                    DisplayName = $"{copy.Title} (New!)"
                };
            }

            if (pickPassive)
            {
                Control freeSlot = FindFreePassiveSlot(passiveSlots);
                PassiveItem chosen = availablePassives[_rng.RandiRange(0, availablePassives.Count - 1)];
                PassiveItem copy = chosen.Duplicate(true) as PassiveItem ?? chosen;

                var itemProp = freeSlot.GetType().GetProperty("Item");
                if (itemProp != null && itemProp.CanWrite)
                {
                    _grantedNewPassiveThisChest = true;
                    return new PendingReward
                    {
                        PassiveCopy = copy,
                        PassiveSlot = freeSlot,
                        DisplayName = $"{copy.Title} (New!)"
                    };
                }
            }
        }

        // --- Attempt: upgrade an existing item (avoid duplicates when possible) ---
        List<Item> upgrades = _options?.GetAvailableUpgrades();
        if (upgrades != null && upgrades.Count > 0)
        {
            // Only offer items that still have a REAL upgrade entry left at their
            // simulated level (repeat offers within one chest advance the offset).
            // Without this filter the chest shows phantom upgrades that silently
            // do nothing when accepted.
            List<Item> pool = new();
            foreach (Item candidate in upgrades)
            {
                if (candidate == null)
                    continue;

                int off = 0;
                upgradeLevelOffsets?.TryGetValue(candidate, out off);
                if (HasRealUpgradeLeft(candidate, off))
                    pool.Add(candidate);
            }

            if (pool.Count > 0)
            {
                List<Item> fresh = new();
                if (offeredUpgrades != null)
                {
                    foreach (Item candidate in pool)
                    {
                        if (!offeredUpgrades.Contains(candidate))
                            fresh.Add(candidate);
                    }
                }

                List<Item> source = fresh.Count > 0 ? fresh : pool;
                Item selected = source[_rng.RandiRange(0, source.Count - 1)];
                offeredUpgrades?.Add(selected);

                int offset = 0;
                if (upgradeLevelOffsets != null)
                {
                    upgradeLevelOffsets.TryGetValue(selected, out offset);
                    upgradeLevelOffsets[selected] = offset + 1;
                }

                return new PendingReward
                {
                    Upgrade = selected,
                    DisplayName = GetUpgradeDisplayText(selected, offset)
                };
            }
        }

        // --- Fallback: gold ---
        Gold gold = GD.Load<Gold>("res://Resources/Items/Gold.tres");
        if (gold == null)
        {
            GD.PushWarning("Could not load Gold resource at res://Resources/Items/Gold.tres");
            return null;
        }
        return new PendingReward { Gold = gold, DisplayName = "Gold" };
    }

    private static string GetUpgradeDisplayText(Item item, int levelOffset = 0)
    {
        if (item == null)
            return "";

        Upgrade upgrade = ResolveNextUpgrade(item, levelOffset);
        if (upgrade != null)
        {
            if (!string.IsNullOrWhiteSpace(upgrade.Description))
                return upgrade.Description.Trim();

            List<string> parts = new();
            if (Mathf.Abs(upgrade.Damage) > 0.0001f)
                parts.Add($"{(upgrade.Damage > 0f ? "+" : "")}{upgrade.Damage:0.##} DMG");
            if (Mathf.Abs(upgrade.Cooldown) > 0.0001f)
                parts.Add($"{(upgrade.Cooldown > 0f ? "+" : "")}{upgrade.Cooldown:0.##}s CD");

            if (parts.Count > 0)
                return string.Join(" / ", parts);
        }

        return $"{item.Title}{GetLevelSuffix(item, levelOffset)}";
    }

    private static Upgrade ResolveNextUpgrade(Item item, int levelOffset = 0)
    {
        int effectiveLevel = GetCurrentLevel(item) + levelOffset;

        if (item is Weapon weapon && weapon.Upgrades != null && weapon.Upgrades.Count > 0)
        {
            int index = Mathf.Clamp(effectiveLevel - 1, 0, weapon.Upgrades.Count - 1);
            return weapon.Upgrades[index];
        }

        var type = item.GetType();
        const BindingFlags flags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        foreach (string name in new[] { "NextUpgrade", "CurrentUpgrade", "Upgrade" })
        {
            if (type.GetProperty(name, flags)?.GetValue(item) is Upgrade propUpgrade)
                return propUpgrade;
            if (type.GetField(name, flags)?.GetValue(item) is Upgrade fieldUpgrade)
                return fieldUpgrade;
        }

        foreach (var prop in type.GetProperties(flags))
        {
            if (prop.GetIndexParameters().Length > 0) continue;
            if (TryPickUpgradeFromSequence(prop.GetValue(item), effectiveLevel, out Upgrade found))
                return found;
        }

        foreach (var field in type.GetFields(flags))
        {
            if (TryPickUpgradeFromSequence(field.GetValue(item), effectiveLevel, out Upgrade found))
                return found;
        }

        return null;
    }

    private static bool TryPickUpgradeFromSequence(object seq, int level, out Upgrade upgrade)
    {
        upgrade = null;
        if (seq == null || seq is string)
            return false;

        if (seq is Array<Upgrade> godotArray && godotArray.Count > 0)
        {
            int index = Mathf.Clamp(level - 1, 0, godotArray.Count - 1);
            upgrade = godotArray[index];
            return upgrade != null;
        }

        if (seq is System.Collections.IEnumerable enumerable)
        {
            List<Upgrade> items = new();
            foreach (object entry in enumerable)
            {
                if (entry is Upgrade up)
                    items.Add(up);
            }

            if (items.Count > 0)
            {
                int index = Mathf.Clamp(level - 1, 0, items.Count - 1);
                upgrade = items[index];
                return upgrade != null;
            }
        }

        return false;
    }

    private static int GetCurrentLevel(Item item)
    {
        var type = item.GetType();
        var prop = type.GetProperty("Level") ?? type.GetProperty("CurrentLevel");
        if (prop != null && prop.PropertyType == typeof(int))
            return (int)prop.GetValue(item);
        return 1;
    }

    /// <summary>
    /// True if the item still has a real upgrade entry for its next level.
    /// Level counts from 1 and the Nth upgrade entry is applied at Level N
    /// (index = Level - 1), matching Weapon.UpgradeItem / PassiveItem.UpgradeItem.
    /// </summary>
    private static bool HasRealUpgradeLeft(Item item, int levelOffset = 0)
    {
        if (item == null)
            return false;

        int index = GetCurrentLevel(item) + levelOffset - 1;

        if (item is Weapon weapon)
            return weapon.Upgrades != null && index >= 0 && index < weapon.Upgrades.Count;

        if (item is PassiveItem passive)
            return passive.Upgrades != null && index >= 0 && index < passive.Upgrades.Count;

        return false;
    }

    private static string GetLevelSuffix(Item item, int levelOffset = 0)
    {
        var prop = item.GetType().GetProperty("Level") ?? item.GetType().GetProperty("CurrentLevel");
        if (prop != null && prop.PropertyType == typeof(int))
            return $" (Lv. {(int)prop.GetValue(item) + 1 + levelOffset})"; // shows the level it WILL become
        return "";
    }

    // ------------------------------------------------------------------
    // Reward slot visuals: icon + name label + Accept/Decline buttons
    // ------------------------------------------------------------------

    private void ShowPendingReward(int index, PendingReward pending)
    {
        if (pending == null || _rewards == null || index < 0 || index >= _rewards.GetChildCount())
            return;

        Node rewardSlot = _rewards.GetChild(index);

        Texture2D icon = pending.Upgrade?.Icon
            ?? pending.WeaponCopy?.Icon
            ?? pending.PassiveCopy?.Icon
            ?? pending.Gold?.Icon;

        SetRewardSlotTexture(index, icon);

        Control ui = EnsureRewardUi(rewardSlot, index);
        Label label = ui.GetNodeOrNull<Label>("RewardLabel");
        if (label != null)
        {
            label.Text = pending.DisplayName;
            label.Show();
        }

        ui.Show();
        PositionRewardUi(rewardSlot, ui);
        Callable.From(() => PositionRewardUi(rewardSlot, ui)).CallDeferred();
    }

    private static readonly Vector2 RewardUiOffset = new(8f, 32f);

    private void PositionRewardUi(Node slot, Control ui)
    {
        Control ctrl = slot as Control;
        if (ui == null || ctrl == null || !IsInstanceValid(ctrl) || !ctrl.IsInsideTree())
            return;

        Vector2 slotSize = ctrl.Size;
        if (slotSize.X < 2f || slotSize.Y < 2f)
            slotSize = new Vector2(100f, 100f); // fallback for unsized controls

        Vector2 center = slotSize * 0.5f + RewardUiOffset;

        Label label = ui.GetNodeOrNull<Label>("RewardLabel");
        if (label != null)
        {
            label.ResetSize();
            label.Position = new Vector2(center.X - label.Size.X * 0.5f, center.Y - label.Size.Y * 0.5f);
        }

        Button accept = ui.GetNodeOrNull<Button>("Accept");
        if (accept != null)
        {
            accept.ResetSize();
            float top = label != null ? label.Position.Y + label.Size.Y + 6f : center.Y + 24f;
            accept.Position = new Vector2(center.X - accept.Size.X * 0.5f, top);
        }
    }

    private void OnAcceptPressed(int index)
    {
        PendingReward pending = _pending[index];
        if (pending == null || pending.Decided)
            return;
        pending.Decided = true;

        if (pending.Upgrade != null)
        {
            pending.Upgrade.UpgradeItem();
        }
        else if (pending.WeaponCopy != null)
        {
            pending.WeaponCopy.Slot = pending.WeaponSlot;
            pending.WeaponSlot.Item = pending.WeaponCopy;

            Player player = ResolvePlayerTyped();
            if (player != null && player.EquippedWeapon == null)
                player.EquippedWeapon = pending.WeaponCopy;
        }
        else if (pending.PassiveCopy != null)
        {
            var itemProp = pending.PassiveSlot.GetType().GetProperty("Item");
            itemProp?.SetValue(pending.PassiveSlot, pending.PassiveCopy);
        }
        else if (pending.Gold != null)
        {
            pending.Gold.PlayerReference = ResolvePlayerReference();
            pending.Gold.Activate();
        }

        ClearRewardSlot(index);
    }

    private void ClearRewardSlot(int index)
    {
        if (_rewards == null || index < 0 || index >= _rewards.GetChildCount())
            return;

        Node rewardSlot = _rewards.GetChild(index);
        SetRewardSlotTexture(index, null);

        var ui = rewardSlot.GetNodeOrNull<Control>("RewardUi");
        if (ui != null) ui.Hide();
    }

    private Control EnsureRewardUi(Node slot, int index)
    {
        Control ui = slot.GetNodeOrNull<Control>("RewardUi");
        if (ui != null)
            return ui;

        ui = new Control
        {
            Name = "RewardUi",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var label = new Label
        {
            Name = "RewardLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(140f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        ui.AddChild(label);

        var accept = new Button
        {
            Name = "Accept",
            Text = "Accept",
            CustomMinimumSize = new Vector2(70, 28)
        };
        ui.AddChild(accept);

        if (slot is Control ctrl)
            ctrl.AddChild(ui);

        int capturedIndex = index;
        accept.Pressed += () => OnAcceptPressed(capturedIndex);
        return ui;
    }

    // ------------------------------------------------------------------
    // Existing helpers (unchanged)
    // ------------------------------------------------------------------

    private static TextureRect FindSlotTextureRect(Node slot)
    {
        if (slot is TextureRect directTexRect)
            return directTexRect;

        foreach (Node child in slot.GetChildren())
        {
            if (child is TextureRect childTexRect)
                return childTexRect;
        }

        return null;
    }

    private void SetRewardSlotTexture(int index, Texture2D icon)
    {
        if (_rewards == null || index < 0 || index >= _rewards.GetChildCount())
            return;

        Node rewardSlot = _rewards.GetChild(index);
        TextureRect texRect = FindSlotTextureRect(rewardSlot);

        if (texRect != null)
        {
            texRect.Texture = icon;
            texRect.Visible = icon != null;
        }
    }

    private CharacterBody3D ResolvePlayerReference()
    {
        if (Owner is Player ownerPlayer)
            return ownerPlayer;

        if (Owner is CharacterBody3D ownerBody)
            return ownerBody;

        Node root = GetTree()?.CurrentScene;
        if (root is Player directPlayer)
            return directPlayer;

        return root?.FindChild("*Player*", owned: false) as Player;
    }

    private Player ResolvePlayerTyped()
    {
        if (Owner is Player ownerPlayer)
            return ownerPlayer;

        Node root = GetTree()?.CurrentScene;
        if (root is Player directPlayer)
            return directPlayer;

        return root?.FindChild("*Player*", owned: false) as Player;
    }

    private static Slot FindFreeWeaponSlot(List<Slot> weaponSlots)
    {
        foreach (Slot slot in weaponSlots)
        {
            if (slot.Item == null)
                return slot;
        }
        return null;
    }

    private static Control FindFreePassiveSlot(List<Control> passiveSlots)
    {
        foreach (Control slot in passiveSlots)
        {
            var itemProp = slot.GetType().GetProperty("Item");
            if (itemProp != null && itemProp.GetValue(slot) == null)
                return slot;
        }
        return null;
    }

    private static void CollectSlotsAndOwnedItems(
        Node node,
        List<Slot> weaponSlots,
        List<Control> passiveSlots,
        HashSet<string> ownedTitles)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Control ctrl && child.GetType().Name == "PassiveSlot")
            {
                passiveSlots.Add(ctrl);
                var itemProp = ctrl.GetType().GetProperty("Item");
                if (itemProp?.GetValue(ctrl) is Item passiveItem && !string.IsNullOrEmpty(passiveItem.Title))
                    ownedTitles.Add(passiveItem.Title);
            }
            else if (child is Slot slot)
            {
                weaponSlots.Add(slot);
                if (slot.Item != null && !string.IsNullOrEmpty(slot.Item.Title))
                    ownedTitles.Add(slot.Item.Title);
            }

            CollectSlotsAndOwnedItems(child, weaponSlots, passiveSlots, ownedTitles);
        }
    }

    /// <summary>
    /// Kept for compatibility if something else calls this directly.
    /// Now builds pending (decide-later) rewards for the given slot range.
    /// </summary>
    public void UpgradeItem(int start, int end)
    {
        if (_options == null && _rewards == null)
            return;

        Player player = ResolvePlayerTyped();
        HashSet<Item> offeredUpgrades = new();
        System.Collections.Generic.Dictionary<Item, int> upgradeLevelOffsets = new();

        for (int index = start; index < end && index < _pending.Length; index++)
        {
            PendingReward pending = BuildPendingReward(player, offeredUpgrades, upgradeLevelOffsets);
            _pending[index] = pending;
            ShowPendingReward(index, pending);
        }
    }

    public void ClearReward()
    {
        for (int i = 0; i < _pending.Length; i++)
            _pending[i] = null;

        if (_rewards == null)
            return;

        for (int i = 0; i < _rewards.GetChildCount(); i++)
            ClearRewardSlot(i);
    }
}