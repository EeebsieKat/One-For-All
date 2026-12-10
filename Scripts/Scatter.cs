using Godot;
using System;
using System.Collections.Generic;

// Scatter.cs — Sparse, grouped scattering of ScatterItem scenes over a
// rectangular area of your 3D map, using Poisson-disc sampling, with a
// circular dead-zone around the world origin (0, 0).
//
// HOW IT PLACES THINGS
//   Poisson-disc sampling picks "group center" positions with blue-noise
//   distribution (MinDistance = minimum distance between GROUPS). Each center
//   then grows a small cluster of 1..N instances of mixed ScatterItems,
//   scattered inside ClusterRadius and kept at least ItemSpacing apart from
//   each other. Net effect: noticeably fewer objects than plain per-item
//   Poisson, and they appear in natural-looking mixed patches instead of a
//   uniform carpet.
//
// SETUP
//   1. Save this file as Scatter.cs (class name must match the file name).
//   2. Add a "Scatter" node to your scene at the center of the region to fill.
//      The area is AreaSize wide (X) and deep (Z), centered on the node.
//   3. Fill the Items list with your ScatterItem resources.
//   4. Generation:
//        - Enable GenerateOnReady to (re)generate when the scene enters the
//          tree (editor and game start alike). Instances are parented to a
//          "ScatterRoot" child and saved with the scene.
//        - At runtime: call Generate() from any script. Clear() removes them.
//
// NOTES
//   - Same Seed + same settings = same layout (deterministic).
//   - Dead-zone is measured in world space from (0, 0) in XZ.
//   - SnapToGround raycasts down from RayOriginHeight, so it follows terrain.
//     Already-spawned instances are excluded so items never stack on each other.
//   - Per-item variety comes from Weight / MinScale / MaxScale /
//     RandomYRotation on the ScatterItem resource (each instance in a group
//     is drawn by Weight, so patches naturally mix item types).

[Tool]
[GlobalClass]
public partial class Scatter : Node3D
{
    private const string RootName = "ScatterRoot";
    private const int AttemptsPerActivePoint = 30;
    private const int PlacementAttemptsPerItem = 10;

    [ExportGroup("Items")]

    /// <summary>ScatterItems to place. Weights are relative.</summary>
    [Export]
    public Godot.Collections.Array<ScatterItem> Items { get; set; } = new();

    [ExportGroup("Area")]

    /// <summary>Region size (X = width, Y = depth), centered on this node.</summary>
    [Export]
    public Vector2 AreaSize { get; set; } = new(100, 100);

    /// <summary>No instances are placed within this world-space XZ radius of (0, 0).</summary>
    [Export(PropertyHint.Range, "0.0,1000.0,0.1,or_greater")]
    public float DeadzoneRadius { get; set; } = 10.0f;

    [ExportGroup("Sparseness")]

    /// <summary>Minimum distance between GROUP centers. Raise for a sparser map.</summary>
    [Export(PropertyHint.Range, "1.0,200.0,0.5,or_greater")]
    public float MinDistance { get; set; } = 50.0f;

    [ExportGroup("Grouping")]

    /// <summary>Minimum number of instances per group (1 = some groups are single objects).</summary>
    [Export(PropertyHint.Range, "1,32")]
    public int MinGroupSize { get; set; } = 2;

    /// <summary>Maximum number of instances per group.</summary>
    [Export(PropertyHint.Range, "1,32")]
    public int MaxGroupSize { get; set; } = 6;

    /// <summary>Radius around a group center in which its instances are scattered.</summary>
    [Export(PropertyHint.Range, "0.5,100.0,0.1,or_greater")]
    public float ClusterRadius { get; set; } = 8.0f;

    /// <summary>Minimum distance between instances inside the same group.</summary>
    [Export(PropertyHint.Range, "0.1,50.0,0.05,or_greater")]
    public float ItemSpacing { get; set; } = 2.0f;

    [ExportGroup("Seed")]

    /// <summary>Deterministic seed. Same seed + same settings = same layout.</summary>
    [Export]
    public int Seed { get; set; } = 12345;

    [ExportGroup("Ground Snapping")]

    /// <summary>If true, each instance is raycast down onto geometry. If false, instances sit at this node's Y.</summary>
    [Export]
    public bool SnapToGround { get; set; } = true;

    /// <summary>Physics layers the ground snap raycast collides with.</summary>
    [Export(PropertyHint.Layers3DPhysics)]
    public uint CollisionMask { get; set; } = 1;

    /// <summary>Height above the sample point from which the downward ray starts.</summary>
    [Export(PropertyHint.Range, "1,4096,or_greater")]
    public float RayOriginHeight { get; set; } = 500.0f;

    /// <summary>If SnapToGround finds no ground below a point, discard that instance instead of leaving it floating.</summary>
    [Export]
    public bool DiscardIfNoGround { get; set; } = true;

    [ExportGroup("Editor")]

    /// <summary>Generate automatically (deferred) when this node enters the tree — in the editor and at game start.</summary>
    [Export]
    public bool GenerateOnReady { get; set; }

    public override void _Ready()
    {
        // Deferred: during _Ready the scene root (and possibly this node's
        // parent) is still "busy setting up children", and adding nodes
        // right then causes "add_child() failed" native errors.
        if (GenerateOnReady)
            CallDeferred(MethodName.Generate);
    }

    /// <summary>Removes every instance generated by this node (everything under ScatterRoot).</summary>
    public void Clear()
    {
        var root = GetNodeOrNull<Node>(RootName);
        if (root == null)
            return;

        foreach (Node child in root.GetChildren())
            child.Free();
    }

    /// <summary>
    /// Clears previous instances and scatters new ones: Poisson-disc samples
    /// become group centers, each group holding several mixed ScatterItem
    /// instances. Must be called while the node is inside the tree.
    /// </summary>
    public void Generate()
    {
        Clear();

        if (!IsInsideTree())
        {
            GD.PushWarning("Scatter: Generate() was called before the node is inside the scene tree.");
            return;
        }

        var pool = new List<ScatterItem>();
        double totalWeight = 0.0;
        if (Items != null)
        {
            foreach (ScatterItem item in Items)
            {
                if (item == null || item.Scene == null || item.Weight <= 0.0f)
                    continue;
                pool.Add(item);
                totalWeight += item.Weight;
            }
        }

        if (pool.Count == 0)
        {
            GD.PushWarning("Scatter: no usable ScatterItems (need a Scene and Weight > 0).");
            return;
        }

        var rng = new Random(Seed);
        Node3D root = GetOrCreateRoot();
        RayCast3D ray = SnapToGround ? CreateGroundRay() : null;
        float deadR2 = DeadzoneRadius * DeadzoneRadius;

        try
        {
            foreach (Vector2 center in PoissonSample(rng))
            {
                int groupSize = rng.Next(MinGroupSize, Math.Max(MinGroupSize, MaxGroupSize) + 1);

                var members = new List<Vector2>();
                for (int m = 0; m < groupSize; m++)
                {
                    Vector2? spot = FindSpotInGroup(center, members, deadR2, rng);
                    if (spot == null)
                        continue; // group is full / dead-zone in the way
                    members.Add(spot.Value);

                    // Pick per instance so patches mix different ScatterItems according to Weight.
                    ScatterItem item = PickWeighted(pool, totalWeight, rng);
                    PlaceItem(item, spot.Value, rng, root, ray);
                }
            }
        }
        finally
        {
            if (ray != null)
                ray.QueueFree();
        }
    }

    // ------------------------------------------------------------------ //
    //  Placement helpers
    // ------------------------------------------------------------------ //

    /// <summary>Finds a spot for one instance inside a group, respecting ItemSpacing and the dead-zone.</summary>
    private Vector2? FindSpotInGroup(Vector2 center, List<Vector2> members, float deadR2, Random rng)
    {
        float spacing2 = ItemSpacing * ItemSpacing;

        for (int attempt = 0; attempt < PlacementAttemptsPerItem; attempt++)
        {
            double angle = rng.NextDouble() * Mathf.Tau;
            // sqrt for uniform density over the disc (not biased to the center).
            float radius = ClusterRadius * Mathf.Sqrt((float)rng.NextDouble());
            var cand = center + new Vector2(Mathf.Cos((float)angle), Mathf.Sin((float)angle)) * radius;

            if (DeadzoneRadius > 0.0f && cand.LengthSquared() < deadR2)
                continue;

            bool tooClose = false;
            foreach (Vector2 other in members)
            {
                if (other.DistanceSquaredTo(cand) < spacing2)
                {
                    tooClose = true;
                    break;
                }
            }
            if (!tooClose)
                return cand;
        }
        return null;
    }

    /// <summary>Instantiates one ScatterItem at the given world XZ position (scale, rotation, ground snap).</summary>
    private void PlaceItem(ScatterItem item, Vector2 xz, Random rng, Node3D root, RayCast3D ray)
    {
        Node3D inst = item.Scene.Instantiate<Node3D>();
        root.AddChild(inst);

        float minS = Mathf.Min(item.MinScale, item.MaxScale);
        float maxS = Mathf.Max(item.MinScale, item.MaxScale);
        float s = minS + (float)rng.NextDouble() * (maxS - minS);
        inst.Scale = Vector3.One * s;

        if (item.RandomYRotation)
            inst.RotateY((float)(rng.NextDouble() * Mathf.Tau));

        var pos = new Vector3(xz.X, GlobalPosition.Y, xz.Y);

        if (SnapToGround)
        {
            if (TrySnapToGround(ray, inst, ref pos))
            {
                // pos.Y now sits on the ground.
            }
            else if (DiscardIfNoGround)
            {
                inst.Free();
                return;
            }
        }

        inst.GlobalPosition = pos;

        if (Engine.IsEditorHint())
            TrySetOwner(inst);
    }

    // ------------------------------------------------------------------ //
    //  Poisson-disc sampling (Bridson 2007). Samples = group centers.
    // ------------------------------------------------------------------ //

    private List<Vector2> PoissonSample(Random rng)
    {
        var result = new List<Vector2>();

        float r = Mathf.Max(MinDistance, 0.05f);
        float cell = r / Mathf.Sqrt(2.0f);

        float minX = GlobalPosition.X - AreaSize.X / 2.0f;
        float minZ = GlobalPosition.Z - AreaSize.Y / 2.0f;
        float maxX = minX + AreaSize.X;
        float maxZ = minZ + AreaSize.Y;

        int gw = Math.Clamp(Mathf.CeilToInt(AreaSize.X / cell), 1, 2048);
        int gh = Math.Clamp(Mathf.CeilToInt(AreaSize.Y / cell), 1, 2048);
        var grid = new int[gw * gh];
        System.Array.Fill(grid, -1);

        float deadR2 = DeadzoneRadius * DeadzoneRadius;

        bool InsideArea(Vector2 p) =>
            p.X >= minX && p.X <= maxX && p.Y >= minZ && p.Y <= maxZ;

        // Dead-zone is around world (0, 0); points are in world XZ already.
        bool OutsideDeadzone(Vector2 p) =>
            DeadzoneRadius <= 0.0f || p.LengthSquared() >= deadR2;

        // Initial seed point (must respect the dead-zone).
        Vector2 first = Vector2.Zero;
        bool found = false;
        for (int tries = 0; tries < 256 && !found; tries++)
        {
            var p = new Vector2(
                (float)(minX + rng.NextDouble() * AreaSize.X),
                (float)(minZ + rng.NextDouble() * AreaSize.Y));
            if (!OutsideDeadzone(p))
                continue;
            first = p;
            found = true;
        }
        if (!found)
            return result; // Dead-zone probably covers the whole area.

        var active = new List<Vector2> { first };
        int ix0 = Math.Clamp((int)((first.X - minX) / cell), 0, gw - 1);
        int iy0 = Math.Clamp((int)((first.Y - minZ) / cell), 0, gh - 1);
        grid[iy0 * gw + ix0] = result.Count;
        result.Add(first);

        while (active.Count > 0)
        {
            int i = rng.Next(active.Count);
            Vector2 p = active[i];
            bool placed = false;

            for (int k = 0; k < AttemptsPerActivePoint && !placed; k++)
            {
                double angle = rng.NextDouble() * Mathf.Tau;
                float radius = r * (1.0f + (float)rng.NextDouble()); // annulus [r, 2r]
                var cand = p + new Vector2(Mathf.Cos((float)angle), Mathf.Sin((float)angle)) * radius;

                if (!InsideArea(cand) || !OutsideDeadzone(cand))
                    continue;

                int ix = Math.Clamp((int)((cand.X - minX) / cell), 0, gw - 1);
                int iy = Math.Clamp((int)((cand.Y - minZ) / cell), 0, gh - 1);

                // Reject if any existing point in the 5x5 cell neighborhood is closer than r.
                bool tooClose = false;
                for (int dy = -2; dy <= 2 && !tooClose; dy++)
                {
                    for (int dx = -2; dx <= 2 && !tooClose; dx++)
                    {
                        int nx = ix + dx;
                        int ny = iy + dy;
                        if (nx < 0 || ny < 0 || nx >= gw || ny >= gh)
                            continue;
                        int idx = grid[ny * gw + nx];
                        if (idx < 0)
                            continue;
                        if (result[idx].DistanceSquaredTo(cand) < r * r)
                            tooClose = true;
                    }
                }
                if (tooClose)
                    continue;

                grid[iy * gw + ix] = result.Count;
                result.Add(cand);
                active.Add(cand);
                placed = true;
            }

            if (!placed)
                active.RemoveAt(i);
        }

        return result;
    }

    // ------------------------------------------------------------------ //
    //  Misc helpers
    // ------------------------------------------------------------------ //

    private static ScatterItem PickWeighted(List<ScatterItem> pool, double totalWeight, Random rng)
    {
        double t = rng.NextDouble() * totalWeight;
        foreach (ScatterItem item in pool)
        {
            t -= item.Weight;
            if (t <= 0.0)
                return item;
        }
        return pool[pool.Count - 1];
    }

    private Node3D GetOrCreateRoot()
    {
        var root = GetNodeOrNull<Node3D>(RootName);
        if (root == null)
        {
            root = new Node3D { Name = RootName };
            AddChild(root);
            if (Engine.IsEditorHint())
                TrySetOwner(root);
        }
        return root;
    }

    private RayCast3D CreateGroundRay()
    {
        // Parented to THIS node, never to the scene root. Adding to the root
        // fails with "parent node is busy setting up children" when Generate()
        // runs during scene setup. Parenting here is always safe, and the
        // world-space conversion in TrySnapToGround keeps it correct even if
        // this node is rotated or scaled.
        var ray = new RayCast3D
        {
            Name = "ScatterGroundRay",
            Enabled = true,
            CollisionMask = CollisionMask,
        };
        AddChild(ray);
        return ray;
    }

    private bool TrySnapToGround(RayCast3D ray, Node3D inst, ref Vector3 pos)
    {
        // Safety net: never raycast with a ray that failed to enter the tree.
        if (!ray.IsInsideTree())
            return false;

        // Exclude already-spawned instances (and this one) so items never land on each other.
        foreach (Node n in inst.FindChildren("*", "CollisionObject3D", true, false))
            ray.AddException((CollisionObject3D)n);

        Vector3 origin = new Vector3(pos.X, pos.Y + RayOriginHeight, pos.Z);
        Vector3 worldTarget = origin + Vector3.Down * (RayOriginHeight * 2.0f + 100.0f);

        ray.GlobalPosition = origin;
        // TargetPosition is relative to the ray itself; converting the world
        // target through the ray's inverse global transform makes the cast
        // point straight down in WORLD space regardless of this node's rotation/scale.
        ray.TargetPosition = ray.GlobalTransform.AffineInverse() * worldTarget;

        ray.ForceRaycastUpdate();

        if (!ray.IsColliding())
            return false;

        pos.Y = ray.GetCollisionPoint().Y;
        return true;
    }

    private void TrySetOwner(Node node)
    {
        Node sceneRoot = GetTree().EditedSceneRoot;
        if (sceneRoot != null && node != sceneRoot)
            node.Owner = sceneRoot;
    }
}