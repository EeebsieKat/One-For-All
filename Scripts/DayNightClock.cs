using Godot;

public partial class DayNightClock : Node
{
	public static DayNightClock Instance { get; private set; }

	// 3 minutes = 180 seconds
	[Export(PropertyHint.Range, "10.0,1800.0,1.0")]
	public float CycleDurationSeconds = 180.0f;

	// 0.25 = noon, 0.75 = peak night (midnight)
	[Export(PropertyHint.Range, "0.0,1.0,0.01")]
	public float StartTimeOfDay = 0.25f;

	// Set > 1.0 (e.g., 10 or 30) while testing to watch the cycle fast-forward; set to 1.0 for normal speed
	[Export(PropertyHint.Range, "0.1,120.0,0.1")]
	public float TimeScale = 1.0f;

	// How much of the 0..1 cycle counts as "night" (0.0..1.0)
	[Export(PropertyHint.Range, "0.05,0.8,0.01")]
	public float NightSpan = 0.35f;

	public float TimeOfDay { get; private set; }

	public override void _EnterTree()
	{
		Instance = this;
	}

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
		TimeOfDay = Mathf.PosMod(StartTimeOfDay, 1.0f);
	}

	public override void _Process(double delta)
	{
		if (GetTree().Paused || CycleDurationSeconds <= 0.0f)
			return;

		float scaledDelta = (float)delta * TimeScale;
		TimeOfDay = (TimeOfDay + (scaledDelta / CycleDurationSeconds)) % 1.0f;
	}

	public float GetNightFactor()
	{
		float distFromNight = Mathf.Abs(Mathf.Wrap(TimeOfDay - 0.75f, -0.5f, 0.5f));
		float halfNight = NightSpan * 0.5f;
		float transitionWidth = 0.12f;

		return 1.0f - Mathf.SmoothStep(halfNight, halfNight + transitionWidth, distFromNight);
	}

	public float GetDuskFactor()
	{
		float nightFactor = GetNightFactor();
		return 1.0f - Mathf.Clamp(
			Mathf.Abs(nightFactor - 0.5f) * 2.0f,
			0.0f,
			1.0f
		);
	}
}