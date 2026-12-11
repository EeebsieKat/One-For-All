using Godot;

[GlobalClass]
public partial class PassiveSlot : SlotBase
{
	private TextureRect _textureRect;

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
		_textureRect = GetIconSlot();

		base._Ready(); // sets ClipContents, creates labels, connects signals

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

	protected override void OnProcess(double delta)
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
}
