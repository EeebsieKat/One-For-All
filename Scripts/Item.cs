using Godot;

[GlobalClass]
public partial class Item : Resource
{
    [Export] public string Title;
    [Export] public Texture2D Icon;

    [Export] public int Level = 1;
    [Export] public int MaxLevel = 5;

    public bool HasUnlimitedMaxLevel()
    {
        return MaxLevel <= 0;
    }

    public virtual bool IsUpgradable()
    {
        return HasUnlimitedMaxLevel() || Level < MaxLevel;
    }

    public virtual bool MaxLevelReached()
    {
        return !HasUnlimitedMaxLevel() && Level >= MaxLevel;
    }

    public virtual void UpgradeItem()
    {
        if (!IsUpgradable())
            return;

        Level += 1;
    }
}