using Godot;
using System;

public partial class Jiggle : Node3D
{
	[Export] public float Amplitude = 0.1f;  // Gentle 10 cm rise and fall
	[Export] public float Frequency = 0.5f;  // One full cycle every 2 seconds

	private float _baseY;
	private float _time;

	public override void _Ready()
	{
		_baseY = Position.Y;
	}

	public override void _Process(double delta)
	{
		_time += (float)delta;
		float offset = MathF.Sin(_time * Frequency * MathF.Tau) * Amplitude;

		Vector3 pos = Position;
		pos.Y = _baseY + offset;
		Position = pos;
	}
}