using Godot;

public partial class GameCam : Node3D
{
	[Export] public Node3D Target;
	[Export] public float HeightOffset = 1.0f;

	[ExportGroup("Top-Down Framing")]
	// -60 to -75 degrees gives a classic angled top-down look; -90 is straight down
	[Export] public float PitchDegrees = -65f;
	[Export] public float YawDegrees = 0f;
	[Export] public float FollowSmoothing = 12f;

	[ExportGroup("Zoom")]
	[Export] public float MinZoom = 4f;
	[Export] public float MaxZoom = 12f;
	[Export] public float ZoomStep = 1.5f;
	[Export] public float ZoomSmoothing = 10f;

	private Node3D cameraPitchNode;
	private SpringArm3D springArm;
	private Camera3D camera;
	private float targetZoom = 14f;

	public override void _Ready()
	{
		// Keep mouse visible for menus and upgrade cards
		Input.MouseMode = Input.MouseModeEnum.Visible;

		if (Target == null && GetParent() is Node3D parentNode)
		{
			Target = parentNode;
		}

		cameraPitchNode = GetNodeOrNull<Node3D>("CameraPitch");
		springArm = GetNodeOrNull<SpringArm3D>("CameraPitch/SpringArm3D");
		camera = GetNodeOrNull<Camera3D>("CameraPitch/SpringArm3D/Camera3D");

		// Set fixed top-down rotation
		RotationDegrees = new Vector3(0, YawDegrees, 0);
		if (cameraPitchNode != null)
		{
			cameraPitchNode.RotationDegrees = new Vector3(PitchDegrees, 0, 0);
		}

		if (springArm != null)
		{
			// Prevent walls or enemies from clipping the camera closer to the player
			springArm.CollisionMask = 0;
			targetZoom = Mathf.Clamp(springArm.SpringLength, MinZoom, MaxZoom);
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Target == null) return;

		Vector3 desiredPos = Target.GlobalPosition + new Vector3(0, HeightOffset, 0);
		float t = 1f - Mathf.Exp(-FollowSmoothing * (float)delta);
		GlobalPosition = GlobalPosition.Lerp(desiredPos, t);
	}

	public override void _Process(double delta)
	{
		if (springArm == null) return;

		float t = 1f - Mathf.Exp(-ZoomSmoothing * (float)delta);
		springArm.SpringLength = Mathf.Lerp(springArm.SpringLength, targetZoom, t);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mb && mb.Pressed)
		{
			if (mb.ButtonIndex == MouseButton.WheelUp)
			{
				targetZoom = Mathf.Max(MinZoom, targetZoom - ZoomStep);
			}
			else if (mb.ButtonIndex == MouseButton.WheelDown)
			{
				targetZoom = Mathf.Min(MaxZoom, targetZoom + ZoomStep);
			}
		}
	}
}