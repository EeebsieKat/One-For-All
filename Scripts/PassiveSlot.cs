using Godot;

[GlobalClass]
public partial class PassiveSlot : PanelContainer
{
	private Item _item;
	private TextureRect _textureRect;
	private Label _nameLabel;
	private Label _levelLabel;
	private Control _labelContainer;
	private int _lastLevel = -1;

	[Export]
	public Item Item
	{
		get => _item;
		set
		{
			_item = value;
			UpdateLabels();

			var iconSlot = GetIconSlot();
			if (iconSlot != null)
			{
				iconSlot.Texture = _item?.Icon;
			}

			if (_item is PassiveItem passiveItem && Owner is Node3D player)
			{
				passiveItem.PlayerReference = player;
			}
		}
	}

	public override void _Ready()
	{
		ClipContents = false;

		_textureRect = GetIconSlot();
		EnsureLabels();
		UpdateLabels();

		if (_textureRect != null && _item != null)
		{
			_textureRect.Texture = _item.Icon;
		}

		if (_item is PassiveItem passiveItem && Owner is Node3D player)
		{
			passiveItem.PlayerReference = player;
		}
	}

	public override void _ExitTree()
	{
		Resized -= PositionLabels;

		if (GetTree() != null)
			GetTree().ProcessFrame -= PositionLabels;
	}

	public override void _Process(double delta)
	{
		if (_item != null)
		{
			int level = GetItemLevel(_item);
			if (level != _lastLevel)
			{
				UpdateLabels();
			}
		}
	}

	private TextureRect GetIconSlot()
	{
		return _textureRect
			?? GetNodeOrNull<TextureRect>("%IconSlot")
			?? GetNodeOrNull<TextureRect>("IconSlot");
	}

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

		Resized -= PositionLabels;
		Resized += PositionLabels;

		GetTree().ProcessFrame -= PositionLabels;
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
		if (item == null)
			return 1;

		if (item is PassiveItem passiveItem)
			return Mathf.Max(1, passiveItem.Level);

		var type = item.GetType();
		const System.Reflection.BindingFlags flags =
			System.Reflection.BindingFlags.Instance |
			System.Reflection.BindingFlags.Public |
			System.Reflection.BindingFlags.NonPublic |
			System.Reflection.BindingFlags.IgnoreCase;

		string[] names = { "Level", "CurrentLevel" };
		foreach (string name in names)
		{
			var prop = type.GetProperty(name, flags);
			if (prop != null && prop.PropertyType == typeof(int))
			{
				return Mathf.Max(1, (int)prop.GetValue(item));
			}

			var field = type.GetField(name, flags);
			if (field != null && field.FieldType == typeof(int))
			{
				return Mathf.Max(1, (int)field.GetValue(item));
			}
		}

		return 1;
	}
}