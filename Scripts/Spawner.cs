using Godot;
using System;

public partial class Spawner : Node3D
{
	[Export] public Player Player;
	[Export] public PackedScene EnemyScene;
	[Export] public EnemyType[] EnemyTypes;
	[Export] public EnemyType[] BossTypes;

	[Export] public float Distance = 15.0f;

	private bool canSpawn = true;
	public int BossIndex
	{
		get => _bossIndex;
		set => _bossIndex = Math.Max(0, value);
	}
	private int _bossIndex = 0;

	// Timer variables
	private int minute = 0;
	public int Minute
	{
		get => minute;
		set
		{
			minute = value;
			var minuteLabel = GetNodeOrNull<Label>("%Minute");
			if (minuteLabel != null)
			{
				minuteLabel.Text = minute.ToString();
			}
		}
	}

	private int second = 0;
	public int Second
	{
		get => second;
		set
		{
			second = value;
			if (second >= 60)
			{
				second -= 60;
				Minute += 1;
			}

			var secondLabel = GetNodeOrNull<Label>("%Second");
			if (secondLabel != null)
			{
				secondLabel.Text = second.ToString("D2");
			}
		}
	}

	public override void _Ready()
	{
	}

	public override void _PhysicsProcess(double delta)
	{
		// Check total enemy count in the "Enemy" group every frame
		if (GetTree().GetNodeCountInGroup("Enemy") < 155)
		{
			canSpawn = true;
		}
		else
		{
			canSpawn = false;
		}
	}

	private float GetMinuteStrengthMultiplier()
	{
		return Mathf.Pow(1.10f, Minute);
	}

	private void Spawn(Vector3 pos, bool elite = false)
	{
		// Stop normal spawns if at the limit, but always allow elites
		if (!canSpawn && !elite) return;
		if (EnemyScene == null) return;

		Node3D enemyInstance = EnemyScene.Instantiate<Node3D>();

		if (enemyInstance is Enemy enemyScript)
		{
			enemyScript.StrengthMultiplier = GetMinuteStrengthMultiplier();

			if (EnemyTypes != null && EnemyTypes.Length > 0)
			{
				int index = Mathf.Min(Minute, EnemyTypes.Length - 1);
				enemyScript.Type = EnemyTypes[index];
			}

			enemyScript.PlayerReference = Player;
			enemyScript.Elite = elite;
		}

		GetTree().CurrentScene.AddChild(enemyInstance);
		enemyInstance.GlobalPosition = pos;
	}

	public void SpawnBoss(Vector3 pos)
	{
		if (EnemyScene == null || BossTypes == null || BossTypes.Length == 0)
			return;

		while (_bossIndex < BossTypes.Length && BossTypes[_bossIndex] == null)
		{
			_bossIndex++;
		}

		if (_bossIndex >= BossTypes.Length)
			return;

		EnemyType bossType = BossTypes[_bossIndex];
		_bossIndex++;

		Node3D enemyInstance = EnemyScene.Instantiate<Node3D>();
		if (enemyInstance is not Enemy bossScript)
		{
			enemyInstance?.QueueFree();
			return;
		}

		GetTree().CurrentScene.AddChild(enemyInstance);

		bossScript.GlobalPosition = pos;
		bossScript.PlayerReference = Player;
		bossScript.StrengthMultiplier = GetMinuteStrengthMultiplier();
		bossScript.Type = bossType;
		bossScript.IsBoss = true;
	}

	private Vector3 GetRandomPosition()
	{
		if (Player == null) return GlobalPosition;

		float randomAngle = (float)GD.RandRange(0.0, 2.0 * Mathf.Pi);

		Vector3 offset = new Vector3(Mathf.Cos(randomAngle), 0, Mathf.Sin(randomAngle)) * Distance;

		return Player.GlobalPosition + offset;
	}

	public void Amount(int number = 1)
	{
		for (int i = 0; i < number; i++)
		{
			Spawn(GetRandomPosition());
		}
	}

	private void _on_timer_timeout()
	{
		Second += 1;
		if (GetTree()?.CurrentScene is GameScene gameScene)
		{
			gameScene.NotifyTimeElapsed(Minute, Second);
		}
		Amount(Second % 60);
	}

	private void _on_pattern_timeout()
	{
		for (int i = 0; i < 75; i++)
		{
			Spawn(GetRandomPosition());
		}
	}

	private void _on_elite_timeout()
	{
		Spawn(GetRandomPosition(), true);
	}

	private void _on_boss_timeout()
	{
		SpawnBoss(GetRandomPosition());
	}
}