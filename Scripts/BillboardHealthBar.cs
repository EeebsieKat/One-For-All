using Godot;

public partial class BillboardHealthBar : Node3D
{
    [ExportGroup("Textures")]
    [Export] public Texture2D FillTexture;
    [Export] public Texture2D OutlineTexture;
    [Export] public Color FillTint = Colors.White;

    [ExportGroup("Layout")]
    [Export] public Vector2I BarSize = new(64, 16);
    [Export] public float HeightAbovePlayer = 1.6f;
    [Export] public float PixelSize = 0.01f;

    [ExportGroup("Behavior")]
    [Export] public bool HideWhenFull = false;

    [ExportGroup("Player")]
    [Export] public NodePath PlayerPath = "..";

    private Player _player;
    private TextureProgressBar _bar;
    private SubViewport _viewport;
    private Sprite3D _sprite;

    public override void _Ready()
    {
        _player = GetNodeOrNull<Player>(PlayerPath) ?? GetParent() as Player;
        Position = new Vector3(0, HeightAbovePlayer, 0);

        _viewport = new SubViewport
        {
            Size = BarSize,
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(_viewport);

        _bar = new TextureProgressBar
        {
            TextureProgress = FillTexture ?? MakeFallbackTexture(),
            TextureOver = OutlineTexture,
            TintProgress = FillTint,
            NinePatchStretch = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MinValue = 0,
            MaxValue = 100,
            Value = 100,
            Size = BarSize,
        };
        _viewport.AddChild(_bar);
        _bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _sprite = new Sprite3D
        {
            Texture = _viewport.GetTexture(),
            PixelSize = PixelSize,
            Centered = true,
            Position = Vector3.Zero,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            DoubleSided = false,
        };
        AddChild(_sprite);

        if (_player != null)
        {
            _bar.MaxValue = _player.MaxHealth;
            _bar.Value = _player.Health;
        }
    }

    public override void _Process(double delta)
    {
        if (_player == null || _bar == null) return;

        // Mirror the exact same values the UI bar reads, every frame,
        // so the two bars can never disagree (damage, heals, max HP ups).
        _bar.MaxValue = _player.MaxHealth;
        _bar.Value = _player.Health;

        if (HideWhenFull)
            Visible = _player.Health < _player.MaxHealth;
    }

    private static Texture2D MakeFallbackTexture()
    {
        Image img = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        img.SetPixel(0, 0, Colors.White);
        return ImageTexture.CreateFromImage(img);
    }
}