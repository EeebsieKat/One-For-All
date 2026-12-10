using Godot;

public partial class MainMenu : Node3D
{
	private const string BlendParam = "parameters/blend_position";

	[Export(PropertyHint.File, "*.tscn")]
	public string GameScenePath = "res://Scenes/GameScene.tscn";

	[Export]
	public AudioStream ClickSound;

	[Export]
	public AudioStream MenuMusic;

	[ExportGroup("Jump")]
	[Export]
	public float JumpDuration = 1.1f;

	// Relative to the model's own orientation: +Z = the way the model faces, Y = up.
	// If he jumps backwards, flip the Z sign (e.g. -3).
	[Export]
	public Vector3 JumpOffset = new Vector3(0f, -2f, 3f);

	// Extra height of the arc above the straight line from start to end.
	[Export]
	public float JumpHeight = 1.5f;

	[ExportGroup("Animations")]
	[Export]
	public StringName IdleAnimation = "idle";

	[Export]
	public StringName JumpRiseAnimation = "jump_rise";

	[Export]
	public StringName FallAnimation = "fall";

	private Button _playButton;
	private Button _controlsButton;
	private Button _quitButton;
	private Control _menuRoot;
	private PanelContainer _controlsPanel;

	private Node3D _model;
	private AnimationPlayer _animPlayer;
	private AnimationTree _animTree;
	private Tween _introTween;
	private bool _isStartingGame;

	private Vector3 _startPosition;
	private Basis _startBasis = Basis.Identity;

	public override void _Ready()
	{
		GetTree().Paused = false;

		if (MenuMusic != null)
		{
			SoundManagert.Instance?.PlayMusic(MenuMusic, loop: true, fadeSeconds: 0.5f);
		}

		_menuRoot = GetNodeOrNull<Control>("MenuLayer/MenuRoot");
		_playButton = GetNodeOrNull<Button>("MenuLayer/MenuRoot/ButtonBox/PlayButton");
		_controlsButton = GetNodeOrNull<Button>("MenuLayer/MenuRoot/ButtonBox/ControlsButton");
		_quitButton = GetNodeOrNull<Button>("MenuLayer/MenuRoot/ButtonBox/QuitButton");

		_model = GetNodeOrNull<Node3D>("Props/PlayerModel");
		_animPlayer = GetNodeOrNull<AnimationPlayer>("Props/PlayerModel/AnimationPlayer");

		if (_model != null)
		{
			_startPosition = _model.Position;
			_startBasis = _model.Transform.Basis.Orthonormalized();
		}
		else
		{
			GD.PushWarning("[MainMenu] Props/PlayerModel not found.");
		}

		SetupAnimationTree();

		if (_playButton != null)
			_playButton.Pressed += OnPlayPressed;

		if (_controlsButton != null)
			_controlsButton.Pressed += OnControlsPressed;

		if (_quitButton != null)
			_quitButton.Pressed += OnQuitPressed;

		SetupControlsOverlay();
	}

	private void SetupAnimationTree()
	{
		if (_animPlayer == null)
		{
			GD.PushWarning("[MainMenu] AnimationPlayer not found; cannot build animation tree.");
			return;
		}

		var blendSpace = new AnimationNodeBlendSpace1D
		{
			MinSpace = 0f,
			MaxSpace = 2f
		};
		blendSpace.AddBlendPoint(MakeAnimNode(IdleAnimation), 0f);
		blendSpace.AddBlendPoint(MakeAnimNode(JumpRiseAnimation), 1f);
		blendSpace.AddBlendPoint(MakeAnimNode(FallAnimation), 2f);

		_animTree = new AnimationTree { Name = "JumpAnimTree" };
		_animPlayer.GetParent().AddChild(_animTree);

		_animTree.AnimPlayer = _animTree.GetPathTo(_animPlayer);
		_animTree.RootNode = _animTree.GetPathTo(_animPlayer.GetNode(_animPlayer.RootNode));
		_animTree.TreeRoot = blendSpace;
		_animTree.Active = true;

		SetBlend(0f);
	}

	private AnimationNodeAnimation MakeAnimNode(StringName animName)
	{
		if (!_animPlayer.HasAnimation(animName))
			GD.PushWarning($"[MainMenu] Animation '{animName}' not found. Available: {string.Join(", ", _animPlayer.GetAnimationList())}");

		return new AnimationNodeAnimation { Animation = animName };
	}

	private void SetBlend(float value)
	{
		_animTree?.Set(BlendParam, value);
	}

	private void SetupControlsOverlay()
	{
		Node menuLayer = GetNodeOrNull<Node>("MenuLayer");
		if (menuLayer == null)
			return;

		_controlsPanel = menuLayer.GetNodeOrNull<PanelContainer>("ControlsPanel");
		if (_controlsPanel != null)
		{
			_controlsPanel.Hide();
			return;
		}

		_controlsPanel = new PanelContainer
		{
			Name = "ControlsPanel",
			Visible = false
		};
		_controlsPanel.SetAnchorsPreset(Control.LayoutPreset.Center);
		_controlsPanel.CustomMinimumSize = new Vector2(680, 380);

		// Push further left (-520f) and higher up (-260f)
		_controlsPanel.Position += new Vector2(-340f, -180f);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 34);
		margin.AddThemeConstantOverride("margin_right", 34);
		margin.AddThemeConstantOverride("margin_top", 28);
		margin.AddThemeConstantOverride("margin_bottom", 28);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 18);

		var header = new Label
		{
			Text = "Controls",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		header.AddThemeFontSizeOverride("font_size", 38);

		var body = new Label
		{
			Text =
				"• Move: Aim / Follow Mouse Cursor\n" +
				"• Dash: Spacebar (Brief Invulnerability)\n" +
				"• Pickups & Chests: Collect XP / Gold & Open Rewards\n" +
				"• Level Up: Choose an Upgrade",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill
		};
		body.AddThemeFontSizeOverride("font_size", 24);
		body.AddThemeConstantOverride("line_spacing", 6);

		var backButton = new Button
		{
			Text = "Back",
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
			CustomMinimumSize = new Vector2(190, 52)
		};
		backButton.AddThemeFontSizeOverride("font_size", 24);
		backButton.Pressed += OnCloseControlsPressed;

		vbox.AddChild(header);
		vbox.AddChild(body);
		vbox.AddChild(backButton);
		margin.AddChild(vbox);
		_controlsPanel.AddChild(margin);
		menuLayer.AddChild(_controlsPanel);
	}

	private void PlayClickSfx()
	{
		SoundManagert.Instance?.PlaySfx(ClickSound);
	}

	private async void OnPlayPressed()
	{
		if (_isStartingGame)
			return;

		PlayClickSfx();

		if (string.IsNullOrEmpty(GameScenePath))
		{
			GD.PushWarning("[MainMenu] GameScenePath is not set.");
			return;
		}

		_isStartingGame = true;

		if (_playButton != null)
			_playButton.Disabled = true;

		if (_menuRoot != null)
			_menuRoot.Hide();

		if (_model == null)
		{
			GD.PushWarning("[MainMenu] PlayerModel not found; loading scene directly.");
			ChangeToGameScene();
			return;
		}

		_introTween?.Kill();
		_introTween = CreateTween();
		_introTween.TweenMethod(Callable.From<float>(UpdateJump), 0f, 1f, JumpDuration);

		await ToSignal(_introTween, Tween.SignalName.Finished);

		if (!IsInsideTree())
			return;

		ChangeToGameScene();
	}

	// t goes 0 -> 1 over the jump.
	private void UpdateJump(float t)
	{
		if (_model == null || !GodotObject.IsInstanceValid(_model))
			return;

		// Offset is rotated by the model's starting orientation, so +Z is "forward" for him.
		Vector3 worldOffset = _startBasis * JumpOffset;
		Vector3 linear = _startPosition + worldOffset * t;
		float arc = JumpHeight * 4f * t * (1f - t);
		_model.Position = linear + new Vector3(0f, arc, 0f);

		// Blend: idle (0) -> jump_rise (1) right after launch, then -> fall (2) around the apex.
		float rise = Mathf.Clamp(t / 0.15f, 0f, 1f);
		float fall = Mathf.Clamp((t - 0.4f) / 0.2f, 0f, 1f);
		SetBlend(rise + fall);
	}

	private void ChangeToGameScene()
	{
		GetTree().Paused = false;
		GetTree().ChangeSceneToFile(GameScenePath);
	}

	private void OnControlsPressed()
	{
		PlayClickSfx();

		if (_controlsPanel == null)
			return;

		if (_menuRoot != null)
			_menuRoot.Hide();

		_controlsPanel.Show();
	}

	private void OnCloseControlsPressed()
	{
		PlayClickSfx();

		if (_controlsPanel != null)
			_controlsPanel.Hide();

		if (_menuRoot != null)
			_menuRoot.Show();
	}

	private void OnQuitPressed()
	{
		PlayClickSfx();
		GetTree().Quit();
	}
}