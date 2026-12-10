using Godot;

[GlobalClass]
public partial class PickupResource : Resource
{
    [Export]
    public string Title { get; set; }

    [Export]
    public PackedScene Model { get; set; }

    [Export]
    public Color GlowColor { get; set; } = new Color(1.0f, 0.85f, 0.2f);

    [Export(PropertyHint.Range, "0.0,10.0,0.1")]
    public float GlowEnergy { get; set; } = 2.0f;

    [Export(PropertyHint.MultilineText)]
    public string Description { get; set; }

    [Export] public AudioStream Sound { get; set; }

    public CharacterBody3D PlayerReference { get; set; }

    public virtual void Activate()
    {
        if (Sound != null)
        {
            SoundManagert soundManager = ResolveSoundManager();
            soundManager?.PlaySfx(Sound);
        }
    }

    private SoundManagert ResolveSoundManager()
    {
        SceneTree tree = PlayerReference?.GetTree() ?? Engine.GetMainLoop() as SceneTree;
        Node root = tree?.Root;
        if (root == null)
            return null;

        if (root.HasNode("SoundManagert"))
            return root.GetNodeOrNull<SoundManagert>("SoundManagert");

        if (root.HasNode("SoundManager"))
            return root.GetNodeOrNull<SoundManagert>("SoundManager");

        return tree.CurrentScene?.FindChild("*SoundManager*", owned: false) as SoundManagert;
    }
}