using Godot;

public partial class DayNightCycle : Node3D
{
	[Export] public DirectionalLight3D SunLight;
	[Export] public WorldEnvironment WorldEnv;

	[ExportGroup("Rain & Audio")]
	[Export] public GpuParticles3D RainParticles;
	[Export] public AudioStreamPlayer RainAudioPlayer;

	// If true, rain audio fades down when paused; if false, it stays at its current rain volume while paused
	[Export] public bool FadeRainOnPause = true;

	[Export(PropertyHint.Range, "0.1,10.0,0.1")]
	public float PauseFadeSpeed = 2.5f;

	// Follow a target (like the Player) so rain always covers the visible area
	[Export] public Node3D FollowTarget;
	[Export] public float RainHeightOffset = 14.0f;

	// 0.0 = never rains, 1.0 = rains during peak night
	[Export(PropertyHint.Range, "0.0,1.0,0.05")]
	public float RainNightThreshold = 0.65f;

	[Export(PropertyHint.Range, "0.1,10.0,0.1")]
	public float RainFadeSpeed = 1.5f;

	[Export(PropertyHint.Range, "-60.0,6.0,0.5")]
	public float RainMaxVolumeDb = -10.0f;

	[ExportGroup("Day / Night Cycle")]
	[Export] public Color DayLightColor = new Color(1.0f, 0.96f, 0.88f);
	[Export] public Color SunsetLightColor = new Color(1.0f, 0.52f, 0.25f);
	[Export] public Color NightLightColor = new Color(0.32f, 0.44f, 0.75f);

	[Export(PropertyHint.Range, "0.0,8.0,0.05")]
	public float DayEnergy = 2.2f;

	[Export(PropertyHint.Range, "0.0,8.0,0.05")]
	public float NightEnergy = 0.25f;

	// Saturation: 1.0 = normal color, < 1.0 = desaturated at night
	[Export(PropertyHint.Range, "0.0,1.5,0.01")]
	public float DaySaturation = 1.0f;

	[Export(PropertyHint.Range, "0.0,1.5,0.01")]
	public float NightSaturation = 0.35f;

	private float _rainIntensity;
	private float _pauseAudioFactor = 1.0f;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		if (RainAudioPlayer != null)
		{
			RainAudioPlayer.ProcessMode = ProcessModeEnum.Always;
			RainAudioPlayer.VolumeDb = -60.0f;
		}

		_rainIntensity = 0.0f;
		_pauseAudioFactor = 1.0f;

		UpdateCycle(0.0f, isPaused: false);
	}

	public override void _Process(double delta)
	{
		float unscaledDelta = (float)delta;
		bool isPaused = GetTree().Paused;

		UpdateCycle(unscaledDelta, isPaused);
	}

	private void UpdateCycle(float unscaledDelta, bool isPaused)
	{
		DayNightClock clock = DayNightClock.Instance;
		if (clock == null)
			return;

		float timeOfDay = clock.TimeOfDay;
		float nightFactor = clock.GetNightFactor();
		float duskFactor = clock.GetDuskFactor();

		if (!isPaused)
		{
			// 1. Rotate DirectionalLight3D
			if (SunLight != null && GodotObject.IsInstanceValid(SunLight))
			{
				float pitchDegrees = -Mathf.Sin((timeOfDay - 0.25f) * Mathf.Tau) * 75.0f;
				Vector3 rot = SunLight.RotationDegrees;
				rot.X = pitchDegrees;
				SunLight.RotationDegrees = rot;

				Color dayOrDusk = DayLightColor.Lerp(SunsetLightColor, duskFactor * 0.75f);
				SunLight.LightColor = dayOrDusk.Lerp(NightLightColor, nightFactor);

				float baseEnergy = Mathf.Lerp(DayEnergy, NightEnergy, nightFactor);
				SunLight.LightEnergy = Mathf.Lerp(baseEnergy, baseEnergy * 0.75f, duskFactor * 0.5f);
			}

			// 2. Desaturate environment as night falls
			if (WorldEnv != null && GodotObject.IsInstanceValid(WorldEnv) && WorldEnv.Environment != null)
			{
				Environment env = WorldEnv.Environment;

				env.AdjustmentEnabled = true;
				env.AdjustmentSaturation = Mathf.Lerp(DaySaturation, NightSaturation, nightFactor);
			}
		}

		// 3. Rain particles & sound (always runs so pause fading works cleanly)
		UpdateRain(unscaledDelta, nightFactor, isPaused);
	}

	private void UpdateRain(float unscaledDelta, float nightFactor, bool isPaused)
	{
		float targetIntensity = nightFactor >= RainNightThreshold ? 1.0f : 0.0f;
		_rainIntensity = Mathf.MoveToward(_rainIntensity, targetIntensity, RainFadeSpeed * unscaledDelta);

		float targetPauseFactor = (isPaused && FadeRainOnPause) ? 0.0f : 1.0f;
		_pauseAudioFactor = Mathf.MoveToward(_pauseAudioFactor, targetPauseFactor, PauseFadeSpeed * unscaledDelta);

		if (RainParticles != null && GodotObject.IsInstanceValid(RainParticles))
		{
			if (FollowTarget != null && GodotObject.IsInstanceValid(FollowTarget) && FollowTarget.IsInsideTree() && !isPaused)
			{
				Vector3 targetPos = FollowTarget.GlobalPosition;
				RainParticles.GlobalPosition = new Vector3(targetPos.X, targetPos.Y + RainHeightOffset, targetPos.Z);
			}

			RainParticles.Emitting = !isPaused && _rainIntensity > 0.02f;
		}

		if (RainAudioPlayer != null && GodotObject.IsInstanceValid(RainAudioPlayer))
		{
			float effectiveAudioLevel = _rainIntensity * _pauseAudioFactor;

			if (effectiveAudioLevel > 0.01f)
			{
				if (!RainAudioPlayer.Playing)
				{
					RainAudioPlayer.Play();
				}

				float db = Mathf.Lerp(-60.0f, RainMaxVolumeDb, effectiveAudioLevel);
				RainAudioPlayer.VolumeDb = db;
			}
			else if (RainAudioPlayer.Playing && _pauseAudioFactor <= 0.01f && !FadeRainOnPause)
			{
				RainAudioPlayer.VolumeDb = -60.0f;
			}
			else if (RainAudioPlayer.Playing && effectiveAudioLevel <= 0.01f && !isPaused)
			{
				RainAudioPlayer.VolumeDb = -60.0f;
				RainAudioPlayer.Stop();
			}
			else if (RainAudioPlayer.Playing && effectiveAudioLevel <= 0.01f)
			{
				RainAudioPlayer.VolumeDb = -60.0f;
			}
		}
	}
}