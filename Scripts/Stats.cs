using Godot;
using System;

[GlobalClass]
public partial class Stats : Resource
{
    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; } = string.Empty;

    [Export] public float MaxHealth { get; set; } = 100.0f;
    [Export] public float Recovery { get; set; } = 0.0f;
    [Export] public float Armor { get; set; } = 0.0f;
    [Export] public float MovementSpeed { get; set; } = 4.1f;
    [Export] public float Might { get; set; } = 1.0f;
    [Export] public float Area { get; set; } = 1.0f;
    [Export] public float Magnet { get; set; } = 1.0f;
    [Export] public int Revival { get; set; } = 0;
    [Export] public float Growth { get; set; } = 1.0f;
}