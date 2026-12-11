using Godot;
using System.Collections.Generic;
using System.Reflection;

/// <summary>
/// Shared behaviour for the HUD item slots (weapon Slot and PassiveSlot):
/// the floating name/level labels that track the panel, and level display.
/// Derived classes only add their item-specific per-frame logic in OnProcess().
/// </summary>
public abstract partial class SlotBase : PanelContainer
{
	protected Item _item;
	protected Label _nameLabel;
	protected Label _levelLabel;
	protected int _lastLevel = -1;

	private Control _labelContainer;
	private Callable _positionLabels;

	// Reflection fallback for Item subtypes that expose a Level/CurrentLevel
	// int member. Cached per concrete type so the per-frame level check in
	// derived slots does not pay the reflection cost every frame.
	private static readonly Dictionary<System.Type, MemberInfo> _levelMemberCache = new();

	public override void _Ready()
	{
		ClipContents = false;

		// One Callable instance is reused for connect, IsConnected and
		// disconnect, so the identity checks can never disagree.
		_positionLabels = Callable.From(PositionLabels);

		EnsureLabels();
	}

	public override void _ExitTree()
	{
		// Guarded disconnects: "-=" on a signal that was never connected logs
		// "Attempt to disconnect a nonexistent connection" and floods the
		// debugger output on every scene load / restart.
		if (IsConnected(Control.SignalName.Resized, _positionLabels))
			Disconnect(Control.SignalName.Resized, _positionLabels);

		SceneTree tree = GetTree();
		if (tree != null && tree.IsConnected(SceneTree.SignalName.ProcessFrame, _positionLabels))
			tree.Disconnect(SceneTree.SignalName.ProcessFrame, _positionLabels);
	}

	public override void _Process(double delta)
	{
		// Label repositioning is handled by the ProcessFrame signal (see
		// EnsureLabels), which also fires while the tree is paused - matching
		// the original behaviour. Only item-specific logic runs here.
		OnProcess(delta);
	}

	/// <summary>Per-frame logic specific to the slot type.</summary>
	protected virtual void OnProcess(double delta) { }

	protected void EnsureLabels()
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

		// Idempotent connects: safe even if this ever runs twice, and no
		// "nonexistent connection" warnings on a fresh instance.
		if (!IsConnected(Control.SignalName.Resized, _positionLabels))
			Connect(Control.SignalName.Resized, _positionLabels);

		SceneTree tree = GetTree();
		if (tree != null && !tree.IsConnected(SceneTree.SignalName.ProcessFrame, _positionLabels))
			tree.Connect(SceneTree.SignalName.ProcessFrame, _positionLabels);

		PositionLabels();
	}

	protected void PositionLabels()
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

	protected void UpdateLabels()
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

	protected static int GetItemLevel(Item item)
	{
		if (item == null)
			return 1;

		if (item is Weapon weapon)
			return Mathf.Max(1, weapon.Level);

		if (item is PassiveItem passiveItem)
			return Mathf.Max(1, passiveItem.Level);

		System.Type type = item.GetType();

		if (!_levelMemberCache.TryGetValue(type, out MemberInfo member))
		{
			const BindingFlags flags =
				BindingFlags.Instance |
				BindingFlags.Public |
				BindingFlags.NonPublic |
				BindingFlags.IgnoreCase;

			member = (MemberInfo)type.GetProperty("Level", flags)
				?? type.GetProperty("CurrentLevel", flags)
				?? (MemberInfo)type.GetField("Level", flags)
				?? type.GetField("CurrentLevel", flags);
			_levelMemberCache[type] = member; // may be null; cached either way so we look once
		}

		if (member is PropertyInfo property && property.PropertyType == typeof(int))
			return Mathf.Max(1, (int)property.GetValue(item));

		if (member is FieldInfo field && field.FieldType == typeof(int))
			return Mathf.Max(1, (int)field.GetValue(item));

		return 1;
	}
}
