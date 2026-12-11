using Godot;
using Godot.Collections;
using System;
using System.Collections.Generic;
using System.Reflection;

public partial class GameScene : Node3D
{
    [Export]
    public string[] IntroLines = new[]
    {
        "WELCOME, PIXEL\n\nYour journey awaits you...",
        "SURVIVE\n\nMonsters are closing in from every direction. Move with your mouse cursor and dash through danger.",
        "LEVEL UP\n\nCollect XP gems to level up, upgrade your weapons, and survive as long as you can!"
    };

    [Export]
    public AudioStream AdvanceSound;

    [Export]
    public Array<Weapon> StartingWeapons = new();

    [Export]
    public Array<PassiveItem> StartingPassives = new();

    [Export(PropertyHint.File, "*.tscn")]
    public string MainMenuScenePath = "";

    [Export]
    public int WinAtMinutes = 0;

    [Export]
    public bool WinOnAllBossesDefeated = true;

    [Export]
    public PackedScene EnemyScene;

    [Export]
    public PackedScene PickupsScene;

    private CanvasLayer _introLayer;
    private Label _titleLabel;
    private Label _bodyLabel;
    private Button _nextButton;

    private CanvasLayer _pauseLayer;
    private Button _resumeButton;
    private Button _restartButton;
    private Button _quitButton;
    private bool _isPausedMenuOpen = false;

    // --- NEW: exit/restart confirmation popup (pause menu) ---
    private CanvasLayer _confirmLayer;
    private Label _confirmMessageLabel;
    private Button _confirmAcceptButton;
    private Button _confirmCancelButton;
    private enum ConfirmAction { None, Restart, Quit }
    private ConfirmAction _pendingConfirmAction = ConfirmAction.None;

    // --- NEW: pause menu items panel ---
    private VBoxContainer _itemsListContainer;
    private Label _itemsHeaderLabel;

    private CanvasLayer _endScreenLayer;
    private Label _endTitleLabel;
    private Label _statsLabel;
    private Button _endRestartButton;
    private Button _endQuitButton;
    private bool _gameEnded = false;

    private int _enemiesDefeated = 0;
    private int _bossesDefeated = 0;
    private int _runGoldGained = 0;

    private readonly RandomNumberGenerator _rng = new();
    private int _currentLineIndex = 0;
    private bool _introActive = false;

    public override void _Ready()
    {
        _rng.Randomize();

        BuildPauseMenu();
        BuildConfirmDialog();
        BuildEndScreen();
        HookPlayerDeath();

        _introLayer = GetNodeOrNull<CanvasLayer>("IntroLayer");
        _titleLabel = GetNodeOrNull<Label>("IntroLayer/IntroPanel/MarginContainer/VBoxContainer/TitleLabel");
        _bodyLabel = GetNodeOrNull<Label>("IntroLayer/IntroPanel/MarginContainer/VBoxContainer/BodyLabel");
        _nextButton = GetNodeOrNull<Button>("IntroLayer/IntroPanel/MarginContainer/VBoxContainer/NextButton");

        if (_nextButton != null)
        {
            _nextButton.Pressed += OnNextPressed;
        }

        if (_introLayer == null || IntroLines == null || IntroLines.Length == 0)
        {
            GetTree().Paused = false;
            return;
        }

        _introLayer.ProcessMode = ProcessModeEnum.Always;
        StartIntro();
    }

    public void RecordGoldEarned(int amount)
    {
        if (amount <= 0)
            return;

        _runGoldGained += amount;
    }

    private void HookPlayerDeath()
    {
        Player player = ResolvePlayer();
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            player.Died -= OnPlayerDied;
            player.Died += OnPlayerDied;
        }
    }

    private void OnPlayerDied()
    {
        ShowEndScreen(isWin: false);
    }

    public void NotifyEnemyDefeated(Enemy enemy)
    {
        if (_gameEnded)
            return;

        _enemiesDefeated++;

        if (enemy != null && enemy.IsBoss)
        {
            _bossesDefeated++;

            if (WinOnAllBossesDefeated && ResolveSpawner() is Spawner spawner)
            {
                int configuredBossCount = 0;
                if (spawner.BossTypes != null)
                {
                    foreach (var bossType in spawner.BossTypes)
                    {
                        if (bossType != null)
                            configuredBossCount++;
                    }
                }

                if (configuredBossCount > 0 && _bossesDefeated >= configuredBossCount)
                {
                    ShowEndScreen(isWin: true);
                }
            }
        }
    }

    public void NotifyTimeElapsed(int minutes, int seconds)
    {
        if (_gameEnded)
            return;

        if (WinAtMinutes > 0 && minutes >= WinAtMinutes)
        {
            ShowEndScreen(isWin: true);
        }
    }

    public void ShowEndScreen(bool isWin)
    {
        if (_gameEnded || _endScreenLayer == null)
            return;

        _gameEnded = true;
        _isPausedMenuOpen = false;
        _pauseLayer?.Hide();

        Player player = ResolvePlayer();
        Spawner spawner = ResolveSpawner();

        int level = player?.Level ?? 1;
        int totalXp = player?.TotalXp ?? 0;
        int mins = spawner?.Minute ?? 0;
        int secs = spawner?.Second ?? 0;

        if (_endTitleLabel != null)
        {
            _endTitleLabel.Text = isWin ? "VICTORY!" : "YOU DIED";
            _endTitleLabel.Modulate = isWin ? new Color(1.0f, 0.85f, 0.25f) : new Color(1.0f, 0.35f, 0.35f);
        }

        if (_statsLabel != null)
        {
            _statsLabel.Text =
                $"Time Survived: {mins}:{secs:D2}\n" +
                $"Level Reached: {level}\n" +
                $"Enemies Defeated: {_enemiesDefeated}\n" +
                $"Bosses Defeated: {_bossesDefeated}\n" +
                $"Total XP: {totalXp}\n" +
                $"Gold Gained This Run: {_runGoldGained}";
        }

        GetTree().Paused = true;
        _endScreenLayer.Show();
        _endRestartButton?.GrabFocus();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_gameEnded)
            return;

        if (_introActive)
        {
            if (@event.IsActionPressed("ui_accept"))
            {
                GetViewport().SetInputAsHandled();
                OnNextPressed();
            }
            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();

            // Confirmation popup takes priority: Esc cancels it instead of
            // toggling (or closing) the pause menu underneath it.
            if (_confirmLayer != null && _confirmLayer.Visible)
            {
                OnConfirmCancelled();
                return;
            }

            TogglePauseMenu();
        }
    }

    private void BuildEndScreen()
    {
        _endScreenLayer = new CanvasLayer
        {
            Name = "EndScreenLayer",
            Layer = 60,
            ProcessMode = ProcessModeEnum.Always,
            Visible = false
        };
        AddChild(_endScreenLayer);

        var backdrop = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0f, 0f, 0f, 0.72f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _endScreenLayer.AddChild(backdrop);

        var center = new CenterContainer
        {
            Name = "CenterContainer"
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _endScreenLayer.AddChild(center);

        var panel = new PanelContainer
        {
            Name = "EndPanel",
            CustomMinimumSize = new Vector2(360f, 0f)
        };
        center.AddChild(panel);

        var margin = new MarginContainer
        {
            Name = "MarginContainer"
        };
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        panel.AddChild(margin);

        var vbox = new VBoxContainer
        {
            Name = "VBoxContainer"
        };
        vbox.AddThemeConstantOverride("separation", 12);
        margin.AddChild(vbox);

        _endTitleLabel = new Label
        {
            Name = "EndTitle",
            Text = "GAME OVER",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _endTitleLabel.AddThemeFontSizeOverride("font_size", 32);
        vbox.AddChild(_endTitleLabel);

        _statsLabel = new Label
        {
            Name = "StatsLabel",
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _statsLabel.AddThemeFontSizeOverride("font_size", 17);
        vbox.AddChild(_statsLabel);

        _endRestartButton = new Button
        {
            Name = "EndRestartButton",
            Text = "Play Again",
            CustomMinimumSize = new Vector2(0f, 42f)
        };
        _endRestartButton.Pressed += OnRestartPressed;
        vbox.AddChild(_endRestartButton);

        _endQuitButton = new Button
        {
            Name = "EndQuitButton",
            Text = string.IsNullOrWhiteSpace(MainMenuScenePath) ? "Quit" : "Main Menu",
            CustomMinimumSize = new Vector2(0f, 42f)
        };
        _endQuitButton.Pressed += OnQuitPressed;
        vbox.AddChild(_endQuitButton);
    }

    private void BuildPauseMenu()
    {
        _pauseLayer = new CanvasLayer
        {
            Name = "PauseLayer",
            Layer = 50,
            ProcessMode = ProcessModeEnum.Always,
            Visible = false
        };
        AddChild(_pauseLayer);

        var backdrop = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0f, 0f, 0f, 0.6f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _pauseLayer.AddChild(backdrop);

        var center = new CenterContainer
        {
            Name = "CenterContainer"
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _pauseLayer.AddChild(center);

        var panel = new PanelContainer
        {
            Name = "PausePanel",
            CustomMinimumSize = new Vector2(380f, 0f)
        };
        center.AddChild(panel);

        var margin = new MarginContainer
        {
            Name = "MarginContainer"
        };
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        panel.AddChild(margin);

        var vbox = new VBoxContainer
        {
            Name = "VBoxContainer"
        };
        vbox.AddThemeConstantOverride("separation", 14);
        margin.AddChild(vbox);

        var title = new Label
        {
            Name = "PauseTitle",
            Text = "PAUSED",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 28);
        vbox.AddChild(title);

        _resumeButton = new Button
        {
            Name = "ResumeButton",
            Text = "Resume",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        _resumeButton.Pressed += OnResumePressed;
        vbox.AddChild(_resumeButton);

        _restartButton = new Button
        {
            Name = "RestartButton",
            Text = "Restart",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        // Pause menu restart asks for confirmation first (run progress is lost).
        _restartButton.Pressed += OnPauseRestartPressed;
        vbox.AddChild(_restartButton);

        // --- NEW: items & upgrades section ---
        _itemsHeaderLabel = new Label
        {
            Name = "ItemsHeader",
            Text = "ITEMS & UPGRADES",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _itemsHeaderLabel.AddThemeFontSizeOverride("font_size", 20);
        vbox.AddChild(_itemsHeaderLabel);

        var scroll = new ScrollContainer
        {
            Name = "ItemsScroll",
            CustomMinimumSize = new Vector2(0f, 180f),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        vbox.AddChild(scroll);

        _itemsListContainer = new VBoxContainer
        {
            Name = "ItemsList",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _itemsListContainer.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_itemsListContainer);

        var quitButton = new Button
        {
            Name = "QuitButton",
            Text = string.IsNullOrWhiteSpace(MainMenuScenePath) ? "Quit" : "Main Menu",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        // Pause menu quit asks for confirmation first (run progress is lost).
        quitButton.Pressed += OnPauseQuitPressed;
        vbox.AddChild(quitButton);
        _quitButton = quitButton;
    }

    private void BuildConfirmDialog()
    {
        _confirmLayer = new CanvasLayer
        {
            Name = "ConfirmLayer",
            Layer = 70, // above the pause menu (50) and end screen (60)
            ProcessMode = ProcessModeEnum.Always,
            Visible = false
        };
        AddChild(_confirmLayer);

        var backdrop = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0f, 0f, 0f, 0.5f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _confirmLayer.AddChild(backdrop);

        var center = new CenterContainer
        {
            Name = "CenterContainer"
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _confirmLayer.AddChild(center);

        var panel = new PanelContainer
        {
            Name = "ConfirmPanel",
            CustomMinimumSize = new Vector2(420f, 0f)
        };
        center.AddChild(panel);

        var margin = new MarginContainer
        {
            Name = "MarginContainer"
        };
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_bottom", 20);
        panel.AddChild(margin);

        var vbox = new VBoxContainer
        {
            Name = "VBoxContainer"
        };
        vbox.AddThemeConstantOverride("separation", 16);
        margin.AddChild(vbox);

        _confirmMessageLabel = new Label
        {
            Name = "ConfirmMessage",
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(360f, 0f)
        };
        _confirmMessageLabel.AddThemeFontSizeOverride("font_size", 18);
        vbox.AddChild(_confirmMessageLabel);

        var buttons = new HBoxContainer
        {
            Name = "Buttons",
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        buttons.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(buttons);

        _confirmCancelButton = new Button
        {
            Name = "CancelButton",
            Text = "Cancel",
            CustomMinimumSize = new Vector2(120f, 40f)
        };
        _confirmCancelButton.Pressed += OnConfirmCancelled;
        buttons.AddChild(_confirmCancelButton);

        _confirmAcceptButton = new Button
        {
            Name = "AcceptButton",
            Text = "Confirm",
            CustomMinimumSize = new Vector2(120f, 40f)
        };
        _confirmAcceptButton.Pressed += OnConfirmAccepted;
        buttons.AddChild(_confirmAcceptButton);
    }

    private void ShowConfirmDialog(ConfirmAction action)
    {
        _pendingConfirmAction = action;

        bool quitToMenu = action == ConfirmAction.Quit && !string.IsNullOrWhiteSpace(MainMenuScenePath);
        string target = action == ConfirmAction.Restart
            ? "restart the run"
            : quitToMenu ? "return to the main menu" : "quit the game";

        _confirmMessageLabel.Text = $"Are you sure you want to {target}?\n\nYour run progress will not be saved.";
        _confirmAcceptButton.Text = action == ConfirmAction.Restart ? "Restart" : (quitToMenu ? "Main Menu" : "Quit");

        _confirmLayer.Show();
        _confirmAcceptButton?.GrabFocus();
    }

    private void HideConfirmDialog()
    {
        _pendingConfirmAction = ConfirmAction.None;
        _confirmLayer?.Hide();
    }

    private void TogglePauseMenu()
    {
        if (_isPausedMenuOpen)
            ClosePauseMenu();
        else
            OpenPauseMenu();
    }

    private void OpenPauseMenu()
    {
        if (_pauseLayer == null || _introActive || _gameEnded)
            return;

        RefreshItemsList();

        _isPausedMenuOpen = true;
        GetTree().Paused = true;
        _pauseLayer.Show();
        _resumeButton?.GrabFocus();
    }

    private void ClosePauseMenu()
    {
        if (_pauseLayer == null)
            return;

        _isPausedMenuOpen = false;
        _pauseLayer.Hide();

        if (!_introActive && !_gameEnded)
            GetTree().Paused = false;
    }

    // --- NEW: items panel refresh and row building ---
    private void RefreshItemsList()
    {
        if (_itemsListContainer == null)
            return;

        foreach (Node child in _itemsListContainer.GetChildren())
            child.QueueFree();

        Player player = ResolvePlayer();
        if (player == null)
        {
            AddInfoRow("No player found.");
            return;
        }

        // --- Weapons ---
        bool anyWeapon = false;
        CollectItemRowsRecursive(player, isWeaponPass: true, ref anyWeapon);

        // --- Passives ---
        bool anyPassive = false;
        CollectItemRowsRecursive(player, isWeaponPass: false, ref anyPassive);

        if (!anyWeapon && !anyPassive)
            AddInfoRow("No items equipped yet.");

        // --- Player stats ---
        AddSectionRow("STATS");
        AddInfoRow($"Level: {player.Level}    Health: {player.Health:0}/{player.MaxHealth:0}");
        AddInfoRow($"Might: {player.Might:0.##}x    Area: +{player.Area:0.##}");
        AddInfoRow($"Armor: {player.Armor:0.##}    Recovery: {player.Recovery:0.##}/s");
        AddInfoRow($"Magnet: {player.Magnet:0.##}    Growth: {player.Growth:0.##}x");
    }

    private void CollectItemRowsRecursive(Node parent, bool isWeaponPass, ref bool anyFound)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (isWeaponPass && child is Slot slot)
            {
                if (slot.Item != null)
                {
                    anyFound = true;
                    AddItemRow(slot.Item);
                }
            }
            else if (!isWeaponPass && child is Control ctrl && child.GetType().Name == "PassiveSlot")
            {
                // Same reflection approach as SetPassiveSlotItem
                var itemProp = ctrl.GetType().GetProperty("Item");
                var item = itemProp?.GetValue(ctrl) as PassiveItem;
                if (item != null)
                {
                    anyFound = true;
                    AddItemRow(item);
                }
            }

            CollectItemRowsRecursive(child, isWeaponPass, ref anyFound);
        }
    }

    private void AddItemRow(GodotObject item)
    {
        string displayName = GetItemName(item);
        string upgradeText = GetItemUpgradeText(item);

        string statsText = "";
        if (item is Weapon w)
            statsText = $"\n      dmg {w.Damage:0.##}   cd {w.Cooldown:0.##}s";

        var row = new Label
        {
            Text = $"{displayName}{upgradeText}{statsText}",
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        row.AddThemeFontSizeOverride("font_size", 15);
        _itemsListContainer.AddChild(row);
    }

    private void AddSectionRow(string text)
    {
        var row = new Label
        {
            Text = text
        };
        row.AddThemeFontSizeOverride("font_size", 14);
        row.Modulate = new Color(1f, 0.85f, 0.4f);
        _itemsListContainer.AddChild(row);
    }

    private void AddInfoRow(string text)
    {
        var row = new Label { Text = text };
        row.AddThemeFontSizeOverride("font_size", 14);
        _itemsListContainer.AddChild(row);
    }

    private static string GetItemName(GodotObject item)
    {
        // Use the item's Title export (Item -> Weapon -> TriShot etc.)
        if (item is Item typedItem && !string.IsNullOrWhiteSpace(typedItem.Title))
            return typedItem.Title;

        if (item is Resource res && !string.IsNullOrWhiteSpace(res.ResourceName))
            return res.ResourceName;

        return item.GetType().Name;
    }

    private static string GetItemUpgradeText(GodotObject item)
    {
        if (item is Weapon weapon)
            return GetWeaponUpgradeText(weapon);

        if (item is PassiveItem passive)
            return GetPassiveUpgradeText(passive);

        return "";
    }

    private static string GetWeaponUpgradeText(Weapon weapon)
    {
        string text = $"  Lv {weapon.Level}";

        if (weapon.MaxLevelReached())
            text += " (MAX)";

        if (weapon.Evolution != null)
        {
            string evoName = GetItemName(weapon.Evolution);
            text += $"\n      evolves into: {evoName}";
        }
        else
        {
            text += "\n      evolves into: None";
        }

        return text;
    }

    private static string GetPassiveUpgradeText(PassiveItem passive)
    {
        string text = $"  Lv {passive.Level}";

        if (passive.MaxLevelReached())
            return text + " (MAX)";

        return text;
    }

    private void OnResumePressed()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        ClosePauseMenu();
    }

    // --- NEW: pause menu buttons open a confirmation popup first ---
    private void OnPauseRestartPressed()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        ShowConfirmDialog(ConfirmAction.Restart);
    }

    private void OnPauseQuitPressed()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        ShowConfirmDialog(ConfirmAction.Quit);
    }

    private void OnConfirmAccepted()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        ConfirmAction action = _pendingConfirmAction;
        HideConfirmDialog();

        if (action == ConfirmAction.Restart)
            DoRestart();
        else if (action == ConfirmAction.Quit)
            DoQuit();
        // ConfirmAction.None: dialog was already dismissed, nothing to do.
    }

    private void OnConfirmCancelled()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        HideConfirmDialog();

        // Back to the pause menu focus (it is still open underneath).
        if (_isPausedMenuOpen)
            _resumeButton?.GrabFocus();
    }

    // End screen: the run is already over, restart/quit immediately.
    private void OnRestartPressed()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        DoRestart();
    }

    private void OnQuitPressed()
    {
        SoundManagert.Instance?.PlaySfx(AdvanceSound);
        DoQuit();
    }

    private void DoRestart()
    {
        _isPausedMenuOpen = false;
        _gameEnded = false;
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    private void DoQuit()
    {
        _isPausedMenuOpen = false;
        _gameEnded = false;
        GetTree().Paused = false;

        if (!string.IsNullOrWhiteSpace(MainMenuScenePath) && ResourceLoader.Exists(MainMenuScenePath))
        {
            GetTree().ChangeSceneToFile(MainMenuScenePath);
        }
        else
        {
            GetTree().Quit();
        }
    }

    private void StartIntro()
    {
        _introActive = true;
        _currentLineIndex = 0;
        GetTree().Paused = true;
        _introLayer.Show();
        ShowCurrentLine();
        _nextButton?.GrabFocus();
    }

    private void ShowCurrentLine()
    {
        string line = IntroLines[_currentLineIndex];

        if (_titleLabel != null && _bodyLabel != null)
        {
            int splitIndex = line.IndexOf("\n\n");
            if (splitIndex >= 0)
            {
                _titleLabel.Text = line.Substring(0, splitIndex);
                _titleLabel.Show();
                _bodyLabel.Text = line.Substring(splitIndex + 2);
            }
            else
            {
                _titleLabel.Hide();
                _bodyLabel.Text = line;
            }
        }
        else if (_bodyLabel != null)
        {
            _bodyLabel.Text = line;
        }

        if (_nextButton != null)
        {
            bool isLastLine = _currentLineIndex >= IntroLines.Length - 1;
            _nextButton.Text = isLastLine ? "Start" : "Continue";
        }
    }

    private void OnNextPressed()
    {
        if (!_introActive)
            return;

        SoundManagert.Instance?.PlaySfx(AdvanceSound);

        _currentLineIndex++;
        if (_currentLineIndex < IntroLines.Length)
        {
            ShowCurrentLine();
            return;
        }

        EndIntro();
    }

    private void EndIntro()
    {
        _introActive = false;

        ResetAndAssignStartingItems();

        if (_introLayer != null)
            _introLayer.Hide();

        GetTree().Paused = false;
    }

    private void ResetAndAssignStartingItems()
    {
        Player player = ResolvePlayer();
        if (player == null)
        {
            GD.PushWarning("[GameScene] Could not find Player to reset/assign starting items.");
            return;
        }

        List<Slot> weaponSlots = new();
        List<Control> passiveSlots = new();

        CollectSlotsAndPassivesRecursive(player, weaponSlots, passiveSlots);

        foreach (Slot slot in weaponSlots)
        {
            if (slot.Item is Circular circularWeapon)
            {
                circularWeapon.Reset();
            }
            slot.Item = null;
        }

        foreach (Control passiveSlot in passiveSlots)
        {
            SetPassiveSlotItem(passiveSlot, null);
        }

        player.EquippedWeapon = null;

        Weapon chosenWeapon = PickRandomNonNull(StartingWeapons);
        if (chosenWeapon != null && weaponSlots.Count > 0)
        {
            Weapon weaponCopy = chosenWeapon.Duplicate(true) as Weapon ?? chosenWeapon;
            weaponSlots[0].Item = weaponCopy;
            player.EquippedWeapon = weaponCopy;
        }

        PassiveItem chosenPassive = PickRandomNonNull(StartingPassives);
        if (chosenPassive != null && passiveSlots.Count > 0)
        {
            PassiveItem passiveCopy = chosenPassive.Duplicate(true) as PassiveItem ?? chosenPassive;
            SetPassiveSlotItem(passiveSlots[0], passiveCopy);
        }
    }

    private static void SetPassiveSlotItem(Control passiveSlot, PassiveItem item)
    {
        var itemProp = passiveSlot.GetType().GetProperty("Item");
        if (itemProp != null && itemProp.CanWrite)
        {
            itemProp.SetValue(passiveSlot, item);
        }
    }

    private static void CollectSlotsAndPassivesRecursive(Node parent, List<Slot> weaponSlots, List<Control> passiveSlots)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is Control ctrl && child.GetType().Name == "PassiveSlot")
            {
                passiveSlots.Add(ctrl);
            }
            else if (child is Slot slot)
            {
                weaponSlots.Add(slot);
            }

            CollectSlotsAndPassivesRecursive(child, weaponSlots, passiveSlots);
        }
    }

    private T PickRandomNonNull<[MustBeVariant] T>(Array<T> pool) where T : GodotObject
    {
        if (pool == null || pool.Count == 0)
            return null;

        List<T> valid = new();
        foreach (T entry in pool)
        {
            if (entry != null)
                valid.Add(entry);
        }

        if (valid.Count == 0)
            return null;

        int idx = _rng.RandiRange(0, valid.Count - 1);
        return valid[idx];
    }

    private Player ResolvePlayer()
    {
        Player direct = GetNodeOrNull<Player>("Player");
        if (direct != null)
            return direct;

        return FindChild("*Player*", owned: false) as Player;
    }

    private Spawner ResolveSpawner()
    {
        Spawner direct = GetNodeOrNull<Spawner>("Spawner");
        if (direct != null)
            return direct;

        return FindChild("*Spawner*", recursive: true, owned: false) as Spawner;
    }
}