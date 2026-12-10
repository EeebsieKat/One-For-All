using Godot;

[Tool]
[GlobalClass]
public partial class VisualTerrainBox : CsgBox3D
{
    private FastNoiseLite _noise;
    private int _subdivisions = 32;
    private float _heightScale = 1.5f;
    private Material _terrainMaterial;
    private MeshInstance3D _meshInstance;

    [ExportGroup("Terrain Settings")]
    [Export]
    public FastNoiseLite Noise
    {
        get => _noise;
        set
        {
            if (_noise != null && _noise.IsConnected(Resource.SignalName.Changed, Callable.From(Generate)))
            {
                _noise.Changed -= Generate;
            }
            _noise = value;
            if (_noise != null)
            {
                _noise.Changed += Generate;
            }
            Generate();
        }
    }

    [Export(PropertyHint.Range, "2,128,1")]
    public int Subdivisions
    {
        get => _subdivisions;
        set
        {
            _subdivisions = Mathf.Max(2, value);
            Generate();
        }
    }

    [Export]
    public float HeightScale
    {
        get => _heightScale;
        set
        {
            _heightScale = value;
            Generate();
        }
    }

    [Export]
    public Material TerrainMaterial
    {
        get => _terrainMaterial;
        set
        {
            _terrainMaterial = value;
            if (_meshInstance != null)
            {
                _meshInstance.MaterialOverride = _terrainMaterial;
            }
        }
    }

    public override void _Ready()
    {
        UseCollision = false;

        if (_noise == null)
        {
            Noise = new FastNoiseLite { Frequency = 0.05f };
        }

        SetupMeshInstance();
        Generate();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationLocalTransformChanged || what == NotificationPostEnterTree)
        {
            Generate();
        }
    }

    public override bool _Set(StringName property, Variant value)
	{
		if (property == PropertyName.Size)
		{
			Callable.From(Generate).CallDeferred();
		}
		return false;
	}


    private void SetupMeshInstance()
    {
        foreach (Node child in GetChildren())
        {
            if (child is MeshInstance3D mesh && mesh.Name == "_VisualTerrainMesh")
            {
                _meshInstance = mesh;
                break;
            }
        }

        if (_meshInstance == null)
        {
            _meshInstance = new MeshInstance3D { Name = "_VisualTerrainMesh" };
            AddChild(_meshInstance);
        }
    }

    private void Generate()
    {
        if (!IsInsideTree())
            return;

        SetupMeshInstance();

        // Hide the solid CSG box geometry while keeping its editor resize gizmos active
        Transparency = 1.0f;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        float stepX = Size.X / _subdivisions;
        float stepZ = Size.Z / _subdivisions;
        float halfX = Size.X * 0.5f;
        float halfZ = Size.Z * 0.5f;
        float baseY = -Size.Y * 0.5f;

        int rowLen = _subdivisions + 1;
        var verts = new Vector3[rowLen * rowLen];
        var uvs = new Vector2[rowLen * rowLen];

        for (int z = 0; z < rowLen; z++)
        {
            for (int x = 0; x < rowLen; x++)
            {
                float px = -halfX + x * stepX;
                float pz = -halfZ + z * stepZ;
                float nVal = _noise != null ? _noise.GetNoise2D(px, pz) : 0.0f;
                float py = baseY + ((nVal + 1.0f) * 0.5f) * _heightScale;

                int idx = z * rowLen + x;
                verts[idx] = new Vector3(px, py, pz);
                uvs[idx] = new Vector2((float)x / _subdivisions, (float)z / _subdivisions);
            }
        }

        for (int z = 0; z < _subdivisions; z++)
        {
            for (int x = 0; x < _subdivisions; x++)
            {
                int i0 = z * rowLen + x;
                int i1 = i0 + 1;
                int i2 = (z + 1) * rowLen + x;
                int i3 = i2 + 1;

                // Triangle 1
                st.SetUV(uvs[i0]); st.AddVertex(verts[i0]);
                st.SetUV(uvs[i1]); st.AddVertex(verts[i1]);
                st.SetUV(uvs[i2]); st.AddVertex(verts[i2]);

                // Triangle 2
                st.SetUV(uvs[i1]); st.AddVertex(verts[i1]);
                st.SetUV(uvs[i3]); st.AddVertex(verts[i3]);
                st.SetUV(uvs[i2]); st.AddVertex(verts[i2]);
            }
        }

        st.GenerateNormals();
        _meshInstance.Mesh = st.Commit();
        _meshInstance.MaterialOverride = _terrainMaterial;
    }
}
