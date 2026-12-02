using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pioneer.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class MapFloorBaker
{
    private const string AssetFolder = "Assets/Models/2026_11_11";
    private const string BakedFloorFolder = "Assets/Models/Generated/MapFloor";
    private const string OriginalSceneGuid = "ec4b19eede201e1439da0e64cba26f9d";
    private const string GroupName = "Baked floor";
    internal const string FloorName = "Floor";
    internal const string RimName = "Descending rim";
    private const string MenuPath = "PIONEER/Map Art/Bake Selected Map Floor";
    private const string HeightMenu = "PIONEER/Map Art/Bake Floor/";
    private const string LowLabel = "PIONEER_FloorLow";
    private const string HighLabel = "PIONEER_FloorHigh";
    private const string BorderPath = "Assets/Tile/MapObject/Border.asset";
    private const string MaterialFolder = AssetFolder + "/Materials";
    private const string WallMaterialPath = MaterialFolder + "/MistWall.mat";
    private const float FloorDepth = .72f;
    private const float LipDepth = .115f;
    private const float WallDepth = 6.4f;

    internal enum FloorHeight { Normal, Low, High }

    [MenuItem(MenuPath, true)]
    [MenuItem(HeightMenu + "낮게", true)]
    [MenuItem(HeightMenu + "보통", true)]
    [MenuItem(HeightMenu + "높게", true)]
    private static bool CanBakeSelection()
    {
        var selected = Selection.activeGameObject;
        return IsEditing && selected && selected.GetComponentInParent<MapRoot>();
    }

    [MenuItem(MenuPath)]
    private static void RebakeSelection() => BakeSelection(null);

    [MenuItem(HeightMenu + "낮게", false, 100)]
    private static void BakeLow() => BakeSelection(FloorHeight.Low);

    [MenuItem(HeightMenu + "보통", false, 101)]
    private static void BakeNormal() => BakeSelection(FloorHeight.Normal);

    [MenuItem(HeightMenu + "높게", false, 102)]
    private static void BakeHigh() => BakeSelection(FloorHeight.High);

    private static void BakeSelection(FloorHeight? height)
    {
        if (!CanBakeSelection()) return;
        var root = Selection.activeGameObject.GetComponentInParent<MapRoot>();
        var scene = root.gameObject.scene;
        string output = OutputFolder(ProjectScenePath(scene.path));
        if (FindMaps(scene).Count() != 1)
            throw new InvalidOperationException("The scene needs exactly one MapRoot to bake.");

        BakeOwned(root, output, height: height);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    internal static bool IsEditing => !EditorApplication.isPlayingOrWillChangePlaymode &&
        !BuildPipeline.isBuildingPlayer;

    internal static bool UsesArt(MapRoot root)
    {
        var art = root.GetComponent<MapArt>();
        return art && art.isActiveAndEnabled;
    }

    internal static IEnumerable<MapRoot> FindMaps(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapRoot>(true));
    }

    private static string ProjectScenePath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string project = Path.GetDirectoryName(Application.dataPath);
        string root = Path.GetFullPath(Application.dataPath).Replace('\\', '/') + "/";
        string fullPath = Path.GetFullPath(Path.Combine(project, path)).Replace('\\', '/');
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !fullPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return null;
        return "Assets/" + fullPath.Substring(root.Length);
    }

    private static string OutputFolder(string scenePath)
    {
        if (scenePath == null)
            throw new InvalidOperationException("Save the map scene under Assets before baking.");
        if (AssetDatabase.AssetPathToGUID(scenePath, AssetPathToGUIDOptions.OnlyExistingAssets) == OriginalSceneGuid)
            return BakedFloorFolder + "/M03_07_Map";

        var id = Hash128.Compute(scenePath.ToLowerInvariant());
        return BakedFloorFolder + "/" + Path.GetFileNameWithoutExtension(scenePath) + "_" + id;
    }

    public static GameObject Bake(MapRoot root, Material surface, Material edge, Material wall, string outputFolder)
    {
        if (!root || !root.gameObject.scene.IsValid() || !IsEditing)
            throw new InvalidOperationException("Bake a MapRoot in an open scene in Edit Mode.");
        if (!surface || !edge || !wall)
            throw new ArgumentException("Assign the floor surface, floor edge and descending wall materials.");
        var scene = root.gameObject.scene;
        var ownedFolder = OutputFolder(ProjectScenePath(scene.path));
        if (!string.Equals(outputFolder?.Replace('\\', '/').TrimEnd('/'), ownedFolder, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use the generated folder owned by the saved map scene.", nameof(outputFolder));
        if (FindMaps(scene).Count() != 1)
            throw new InvalidOperationException("The scene needs exactly one MapRoot to bake.");

        var group = BakeOwned(root, ownedFolder, new[] { surface, edge }, new[] { wall });
        EditorSceneManager.MarkSceneDirty(scene);
        return group.gameObject;
    }

    internal sealed class FloorShape
    {
        public readonly FloorHeight Height;
        public readonly Grid Grid;
        public readonly BoundsInt Bounds;
        public readonly Vector3 XAxis;
        public readonly Vector3 YAxis;
        public readonly Vector3 Up;
        public readonly HashSet<Vector3Int> OccupiedFloor;
        private readonly Vector3 _localOrigin;
        private readonly Vector3 _localX;
        private readonly Vector3 _localY;
        private readonly Vector3 _localDepth;

        public FloorShape(Transform root, Grid grid, Tilemap tiles, TileBase border, BoundsInt bounds,
            Vector3 origin, Vector3 xAxis, Vector3 yAxis, Vector3 up, FloorHeight height)
        {
            Height = height;
            Grid = grid;
            Bounds = bounds;
            XAxis = xAxis;
            YAxis = yAxis;
            Up = up;
            _localOrigin = root.InverseTransformPoint(origin);
            _localX = root.InverseTransformVector(xAxis);
            _localY = root.InverseTransformVector(yAxis);
            _localDepth = root.InverseTransformVector(up * xAxis.magnitude);
            OccupiedFloor = new HashSet<Vector3Int>();
            foreach (var cell in bounds.allPositionsWithin)
                if (tiles.GetTile(cell) != border)
                    OccupiedFloor.Add(cell);
        }

        public bool Matches(FloorShape other)
        {
            return Height == other.Height && Bounds.Equals(other.Bounds) && _localOrigin == other._localOrigin &&
                _localX == other._localX && _localY == other._localY && _localDepth == other._localDepth &&
                OccupiedFloor.SetEquals(other.OccupiedFloor);
        }
    }

    private static FloorHeight ReadHeight(MapRoot root)
    {
        var filter = root.transform.Find(GroupName + "/" + FloorName)?.GetComponent<MeshFilter>();
        var mesh = filter ? filter.sharedMesh : null;
        if (!mesh && ProjectScenePath(root.gameObject.scene.path) is string path)
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(OutputFolder(path) + "/Floor.asset");
        if (!mesh) return FloorHeight.Normal;
        var labels = AssetDatabase.GetLabels(mesh);
        if (labels.Contains(LowLabel)) return FloorHeight.Low;
        return labels.Contains(HighLabel) ? FloorHeight.High : FloorHeight.Normal;
    }

    private static void SaveHeight(Mesh mesh, FloorHeight height)
    {
        var labels = AssetDatabase.GetLabels(mesh);
        if (labels.Contains(LowLabel) == (height == FloorHeight.Low) &&
            labels.Contains(HighLabel) == (height == FloorHeight.High)) return;
        var kept = labels.Where(label => label != LowLabel && label != HighLabel).ToList();
        if (height == FloorHeight.Low) kept.Add(LowLabel);
        if (height == FloorHeight.High) kept.Add(HighLabel);
        AssetDatabase.SetLabels(mesh, kept.ToArray());
    }

    internal static bool TryReadShape(MapRoot root, out FloorShape shape, FloorHeight? height = null)
    {
        shape = null;
        using var data = new SerializedObject(root);
        var grid = data.FindProperty("_grid").objectReferenceValue as Grid;
        var tiles = data.FindProperty("_objectTilemap").objectReferenceValue as Tilemap;
        var bounds = data.FindProperty("_cellBounds").boundsIntValue;
        var border = AssetDatabase.LoadAssetAtPath<TileBase>(BorderPath);
        if (!grid || !tiles || !border || bounds.size.z != 1 || grid.cellLayout != GridLayout.CellLayout.Rectangle)
            return false;

        Vector3 origin = grid.CellToWorld(Vector3Int.zero);
        Vector3 xAxis = grid.CellToWorld(Vector3Int.right) - origin;
        Vector3 yAxis = grid.CellToWorld(Vector3Int.up) - origin;
        Vector3 up = Vector3.Cross(yAxis, xAxis).normalized;
        if (up.sqrMagnitude < .5f) return false;
        shape = new FloorShape(root.transform, grid, tiles, border, bounds, origin, xAxis, yAxis, up,
            height ?? ReadHeight(root));
        return true;
    }

    internal static (Mesh Floor, Mesh Rim) BuildMeshes(MapRoot root, FloorShape shape)
    {
        var grid = shape.Grid;
        var bounds = shape.Bounds;
        var xAxis = shape.XAxis;
        var yAxis = shape.YAxis;
        var up = shape.Up;
        float tileWidth = xAxis.magnitude;
        var occupiedFloor = shape.OccupiedFloor;

        var floor = new QuadMesh(2);
        var rim = new QuadMesh(1);
        // Apricot Junction's thin tile ends at its solid edge, 0.387 cell widths below the surface.
        float scale = shape.Height == FloorHeight.High ? 2f : 1f;
        bool thin = shape.Height == FloorHeight.Low;
        Vector3 lip = -up * ((thin ? .025f : LipDepth * scale) * tileWidth);
        Vector3 slab = -up * ((thin ? .387f : FloorDepth * scale) * tileWidth);
        Vector3 bottom = slab - up * (WallDepth * scale * tileWidth);
        foreach (var cell in bounds.allPositionsWithin)
        {
            if (!occupiedFloor.Contains(cell)) continue;
            Vector3 sw = grid.CellToWorld(cell);
            Vector3 se = sw + xAxis;
            Vector3 ne = se + yAxis;
            Vector3 nw = sw + yAxis;
            floor.Add(root.transform, sw, se, ne, nw, up, 0);
            floor.Add(root.transform, sw + slab, se + slab, ne + slab, nw + slab, -up, 1);
            if (!occupiedFloor.Contains(cell + Vector3Int.down)) AddSide(sw, se, -yAxis, .25f);
            if (!occupiedFloor.Contains(cell + Vector3Int.right)) AddSide(se, ne, xAxis, .75f);
            if (!occupiedFloor.Contains(cell + Vector3Int.up)) AddSide(ne, nw, yAxis, .25f);
            if (!occupiedFloor.Contains(cell + Vector3Int.left)) AddSide(nw, sw, -xAxis, .75f);
        }

        return (floor.Create(FloorName), rim.Create(RimName));

        void AddSide(Vector3 a, Vector3 b, Vector3 outward, float rampColumn)
        {
            floor.Add(root.transform, a, b, b + lip, a + lip, outward, 1);
            floor.Add(root.transform, a + lip, b + lip, b + slab, a + slab, outward, 1);
            if (!thin)
                rim.Add(root.transform, a + slab, b + slab, b + bottom, a + bottom, outward, 0, rampColumn);
        }
    }

    private static Transform BakeOwned(MapRoot root, string outputFolder, Material[] floorMaterials = null,
        Material[] rimMaterials = null, FloorHeight? height = null)
    {
        if (!TryReadShape(root, out var shape, height))
            throw new InvalidOperationException("The MapRoot must reference a rectangular Grid, its object Tilemap and a one-layer map range.");

        var group = BakedGroup(root);
        if (!group)
        {
            floorMaterials ??= DefaultMaterials(FloorName);
            rimMaterials ??= DefaultMaterials(RimName);
        }

        string floorPath = outputFolder + "/Floor.asset";
        string rimPath = outputFolder + "/DescendingRim.asset";
        var ownedFloor = FindGeneratedMesh(floorPath);
        var ownedRim = FindGeneratedMesh(rimPath);
        bool usePreview = MapFloorPreview.TryGetMeshes(root, shape, out var meshes);
        if (!usePreview) meshes = BuildMeshes(root, shape);
        try
        {
            EnsureFolder(outputFolder);
            var floor = SaveMesh(meshes.Floor, ownedFloor, floorPath);
            var rim = SaveMesh(meshes.Rim, ownedRim, rimPath);
            if (!group)
            {
                group = new GameObject(GroupName).transform;
                group.SetParent(root.transform, false);
            }
            SetPart(group, FloorName, floor, floorMaterials);
            SetPart(group, RimName, rim, rimMaterials);
            SaveHeight(floor, shape.Height);
            MapFloorPreview.RequestRefresh();
            return group;
        }
        finally
        {
            if (!usePreview)
            {
                Object.DestroyImmediate(meshes.Floor);
                Object.DestroyImmediate(meshes.Rim);
            }
        }
    }

    internal static Transform BakedGroup(MapRoot root)
    {
        var group = root.transform.Find(GroupName);
        if (group && (group.childCount != 2 || !IsGeneratedPart(group.Find(FloorName)) || !IsGeneratedPart(group.Find(RimName))))
            throw new InvalidOperationException("The Baked floor group already contains unexpected objects.");
        return group;
    }

    private static bool IsGeneratedPart(Transform part) =>
        part && part.GetComponent<MeshFilter>() && part.GetComponent<MeshRenderer>();

    internal static Material[] DefaultMaterials(string partName)
    {
        var materials = partName == FloorName
            ? new[] { AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Floor_v2.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Floor_Edge_v2.mat") }
            : new[] { AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath) };
        if (materials.Any(material => !material))
            throw new InvalidOperationException("The default map floor or rim materials are missing.");
        return materials;
    }

    internal static MeshRenderer SetPart(Transform group, string name, Mesh mesh, Material[] materials)
    {
        Transform part = group.Find(name);
        if (!part)
        {
            part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.gameObject.hideFlags = group.gameObject.hideFlags;
            part.SetParent(group, false);
        }
        SetMesh(part.GetComponent<MeshFilter>(), mesh);
        var renderer = part.GetComponent<MeshRenderer>();
        if (materials == null) return renderer;

        if (!renderer.sharedMaterials.SequenceEqual(materials)) renderer.sharedMaterials = materials;
        var shadowMode = name == FloorName ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (renderer.shadowCastingMode != shadowMode) renderer.shadowCastingMode = shadowMode;
        if (renderer.receiveShadows != (name == FloorName)) renderer.receiveShadows = name == FloorName;
        return renderer;
    }

    private static void SetMesh(MeshFilter filter, Mesh mesh)
    {
        if (filter.sharedMesh == mesh) return;
        filter.sharedMesh = mesh;
        if (PrefabUtility.IsPartOfPrefabInstance(filter))
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
    }

    private static Mesh FindGeneratedMesh(string path)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset && !(asset is Mesh))
            throw new InvalidOperationException("A different asset occupies the generated mesh path: " + path);
        return asset as Mesh;
    }

    private static Mesh SaveMesh(Mesh mesh, Mesh existing, string path)
    {
        if (existing && SameMesh(mesh, existing)) return existing;

        if (!existing)
        {
            var copy = Object.Instantiate(mesh);
            copy.name = mesh.name;
            copy.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        existing.Clear(false);
        existing.indexFormat = mesh.indexFormat;
        existing.vertices = mesh.vertices;
        existing.normals = mesh.normals;
        existing.uv = mesh.uv;
        existing.subMeshCount = mesh.subMeshCount;
        for (int slot = 0; slot < mesh.subMeshCount; slot++)
            existing.SetTriangles(mesh.GetTriangles(slot), slot, false);
        existing.bounds = mesh.bounds;
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
    }

    private static bool SameMesh(Mesh a, Mesh b)
    {
        if (a.vertexCount != b.vertexCount || a.subMeshCount != b.subMeshCount || a.indexFormat != b.indexFormat ||
            !a.bounds.Equals(b.bounds) || !a.vertices.SequenceEqual(b.vertices) ||
            !a.normals.SequenceEqual(b.normals) || !a.uv.SequenceEqual(b.uv))
            return false;

        for (int i = 0; i < a.subMeshCount; i++)
            if (a.GetTopology(i) != b.GetTopology(i) || !a.GetIndices(i).SequenceEqual(b.GetIndices(i)))
                return false;
        return true;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private sealed class QuadMesh
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int>[] _triangles;

        public QuadMesh(int submeshCount)
        {
            _triangles = new List<int>[submeshCount];
            for (int i = 0; i < submeshCount; i++)
                _triangles[i] = new List<int>();
        }

        public void Add(Transform root, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int slot, float rampColumn = -1)
        {
            int first = _vertices.Count;
            bool reverse = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0;
            _vertices.Add(root.InverseTransformPoint(a));
            _vertices.Add(root.InverseTransformPoint(b));
            _vertices.Add(root.InverseTransformPoint(c));
            _vertices.Add(root.InverseTransformPoint(d));
            float left = rampColumn < 0 ? 0 : rampColumn;
            float right = rampColumn < 0 ? 1 : rampColumn;
            _uvs.AddRange(new[] { new Vector2(left, 1), new Vector2(right, 1), new Vector2(right, 0), new Vector2(left, 0) });
            if (reverse)
                _triangles[slot].AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            else
                _triangles[slot].AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        public Mesh Create(string name)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
                subMeshCount = _triangles.Length
            };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            for (int slot = 0; slot < _triangles.Length; slot++)
                mesh.SetTriangles(_triangles[slot], slot);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
