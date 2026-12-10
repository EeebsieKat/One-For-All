using Godot;
using System;

public partial class Pickups : Area3D
{
    [Export] public float Speed = 8.0f;
    [Export] public PickupResource Type;

    // Optional: assign your own radial PNG/NoiseTexture2D, or leave null to auto-generate one
    [Export] public Texture2D GroundGlowTexture;
    [Export] public float GroundGlowSize = 1.5f;

    [Export] public Node3D _playerReference;
    private Vector3 _direction = Vector3.Zero;
    private bool _canFollow = false;

    public Vector3 SpawnPosition { get; set; }

    public override void _Ready()
    {
        GlobalPosition = SpawnPosition;

        if (Type != null && Type.Model != null)
        {
            var modelNode = GetNodeOrNull<Node3D>("Model");
            if (modelNode != null)
            {
                foreach (Node child in modelNode.GetChildren())
                {
                    child.QueueFree();
                }

                Node3D modelInstance = Type.Model.Instantiate<Node3D>();
                modelNode.AddChild(modelInstance);

                ApplyEmission(modelInstance, Type.GlowColor, Type.GlowEnergy);
                CreateCheapGroundGlow(Type.GlowColor, Type.GlowEnergy);
            }
        }
    }

    private void ApplyEmission(Node root, Color glowColor, float glowEnergy)
    {
        if (glowEnergy <= 0.0f)
        {
            return;
        }

        if (root is MeshInstance3D meshInstance && meshInstance.Mesh != null)
        {
            int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (int surface = 0; surface < surfaceCount; surface++)
            {
                Material activeMaterial = meshInstance.GetActiveMaterial(surface);
                if (activeMaterial is StandardMaterial3D standardMat)
                {
                    var emissiveMat = (StandardMaterial3D)standardMat.Duplicate();

                    // Add keeps emission bright instead of multiplying against dark albedo
                    emissiveMat.EmissionEnabled = true;
                    emissiveMat.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add;
                    emissiveMat.Emission = glowColor;

                    // Cap slightly so texture contrast isn't completely blown out
                    emissiveMat.EmissionEnergyMultiplier = Mathf.Clamp(glowEnergy * 0.65f, 0.2f, 2.2f);

                    meshInstance.SetSurfaceOverrideMaterial(surface, emissiveMat);
                }
            }
        }

        foreach (Node child in root.GetChildren())
        {
            ApplyEmission(child, glowColor, glowEnergy);
        }
    }

    private Texture2D GetOrCreateRadialGlowTexture()
    {
        if (GroundGlowTexture != null)
        {
            return GroundGlowTexture;
        }

        var gradient = new Gradient();
        gradient.Colors = new Color[]
        {
            new Color(1.0f, 1.0f, 1.0f, 0.9f),
            new Color(1.0f, 1.0f, 1.0f, 0.35f),
            new Color(1.0f, 1.0f, 1.0f, 0.0f)
        };
        gradient.Offsets = new float[] { 0.0f, 0.45f, 1.0f };

        var tex = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Width = 64,
            Height = 64
        };

        GroundGlowTexture = tex;
        return GroundGlowTexture;
    }

    private void CreateCheapGroundGlow(Color glowColor, float glowEnergy)
    {
        if (glowEnergy <= 0.0f)
        {
            return;
        }

        Texture2D glowTex = GetOrCreateRadialGlowTexture();

        var planeMesh = new PlaneMesh
        {
            Size = new Vector2(GroundGlowSize, GroundGlowSize)
        };

        float alpha = Mathf.Clamp(glowEnergy * 0.22f, 0.15f, 0.75f);

        var glowMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoTexture = glowTex,
            AlbedoColor = new Color(glowColor.R, glowColor.G, glowColor.B, alpha)
        };

        var groundGlow = new MeshInstance3D
        {
            Name = "CheapGroundGlow",
            Mesh = planeMesh,
            MaterialOverride = glowMat,
            Position = new Vector3(0, 0.02f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        AddChild(groundGlow);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_playerReference != null && _canFollow)
        {
            _direction = (_playerReference.GlobalPosition - GlobalPosition).Normalized();
            GlobalPosition += _direction * Speed * (float)delta;
        }
    }

    public void Follow(Node3D target, bool gemFlag = false)
    {
        if (Type is ChestResource)
        {
            return;
        }

        if (gemFlag)
        {
            if (IsGemType(Type))
            {
                AssignFollowTarget(target);
            }
            return;
        }

        AssignFollowTarget(target);
    }

    private void AssignFollowTarget(Node3D target)
    {
        _playerReference = target;
        _canFollow = true;

        if (Type != null && target is CharacterBody3D body)
        {
            Type.PlayerReference = body;
        }
    }

    private static bool IsGemType(PickupResource pickupType)
    {
        if (pickupType == null)
            return false;

        string typeName = pickupType.GetType().Name;
        return typeName.Contains("Gem", StringComparison.OrdinalIgnoreCase);
    }

    private void _on_body_entered(Node3D body)
    {
        if (body == _playerReference || body is Player)
        {
            if (Type != null)
            {
                if (body is Player player)
                {
                    Type.PlayerReference = player;
                }
                else if (_playerReference is Player refPlayer)
                {
                    Type.PlayerReference = refPlayer;
                }

                Type.Activate();
            }
            QueueFree();
        }
    }
}