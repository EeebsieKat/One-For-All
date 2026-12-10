using Godot;

public partial class SoundManagert : Node3D
{
	public static SoundManagert Instance { get; private set; }

	[Export]
	public AudioStream DefaultMusic;

	private AudioStreamPlayer _musicPlayer;
	private Tween _musicTween;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Instance = this;

		_musicPlayer = new AudioStreamPlayer
		{
			Name = "MusicPlayer",
			Bus = "Music"
		};
		AddChild(_musicPlayer);

		if (DefaultMusic != null)
		{
			PlayMusic(DefaultMusic, loop: true);
		}
	}

	public void PlayMusic(AudioStream track, bool loop = true, float fadeSeconds = 0.5f, bool restartIfSame = false)
	{
		if (_musicPlayer == null)
			return;

		if (track == null)
		{
			StopMusic(fadeSeconds);
			return;
		}

		// Enable looping on imported AudioStream if supported (e.g. AudioStreamOggVorbis, AudioStreamMP3, AudioStreamWav)
		SetStreamLoop(track, loop);

		if (!restartIfSame && _musicPlayer.Stream == track && _musicPlayer.Playing)
		{
			FadeMusicToDb(0f, fadeSeconds);
			return;
		}

		_musicTween?.Kill();
		_musicPlayer.Stream = track;
		_musicPlayer.VolumeDb = fadeSeconds > 0f ? -40f : 0f;
		_musicPlayer.Play();

		if (fadeSeconds > 0f)
		{
			FadeMusicToDb(0f, fadeSeconds);
		}
	}

	public void StopMusic(float fadeSeconds = 0.5f)
	{
		if (_musicPlayer == null || !_musicPlayer.Playing)
			return;

		_musicTween?.Kill();

		if (fadeSeconds <= 0f)
		{
			_musicPlayer.Stop();
			return;
		}

		_musicTween = CreateTween();
		_musicTween.SetPauseMode(Tween.TweenPauseMode.Process);
		_musicTween.TweenProperty(_musicPlayer, "volume_db", -40f, fadeSeconds);
		_musicTween.TweenCallback(Callable.From(() => _musicPlayer.Stop()));
	}

	private void FadeMusicToDb(float targetDb, float fadeSeconds)
	{
		if (_musicPlayer == null)
			return;

		_musicTween?.Kill();

		if (fadeSeconds <= 0f)
		{
			_musicPlayer.VolumeDb = targetDb;
			return;
		}

		_musicTween = CreateTween();
		_musicTween.SetPauseMode(Tween.TweenPauseMode.Process);
		_musicTween.TweenProperty(_musicPlayer, "volume_db", targetDb, fadeSeconds);
	}

	private static void SetStreamLoop(AudioStream stream, bool loop)
	{
		if (stream == null)
			return;

		// Godot 4 stream types expose "Loop" as a property/member when supported
		if (stream.HasMethod("set_loop"))
		{
			stream.Call("set_loop", loop);
		}
		else if (stream is AudioStreamOggVorbis ogg)
		{
			ogg.Loop = loop;
		}
		else if (stream is AudioStreamMP3 mp3)
		{
			mp3.Loop = loop;
		}
	}

	public void PlaySfx(AudioStream sfx)
	{
		if (sfx == null)
			return;

		var sfxPlayer = new AudioStreamPlayer
		{
			Stream = sfx,
			Bus = "SFX"
		};

		AddChild(sfxPlayer);
		sfxPlayer.Finished += sfxPlayer.QueueFree;
		sfxPlayer.Play();
	}

	public void PlayLoudSfx(AudioStream sfx)
	{
		if (sfx == null)
			return;

		var sfxPlayer = new AudioStreamPlayer
		{
			Stream = sfx,
			Bus = "Loud SFX"
		};

		AddChild(sfxPlayer);
		sfxPlayer.Finished += sfxPlayer.QueueFree;
		sfxPlayer.Play();
	}
}