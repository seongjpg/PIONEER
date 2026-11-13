using System;
using System.Collections.Generic;
using System.IO;
using Pioneer.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class RkdaFloorBaker
{
    private const string RootFolder = "Assets/RkdaTest";
    private const string AssetFolder = "Assets/Models/2026_11_11";
    private const string BakedFloorFolder = RootFolder + "/BakedFloor";
    private const string GroupName = "Baked floor";
    private const string FloorName = "Floor";
    private const string RimName = "Descending rim";
    private const string MenuPath = "PIONEER/RkdaTest/Bake Selected Map Floor";
    private const string BorderPath = "Assets/Tile/MapObject/Border.asset";
    private const string MaterialFolder = AssetFolder + "/Materials";
    private const string WallMaterialPath = MaterialFolder + "/MistWall.mat";
    private const float FloorDepth = .72f;
    private const float LipDepth = .115f;
    private const float WallDepth = 6.4f;

    [MenuItem(MenuPath, true)]
    private static bool CanBakeSelection()
    {
        var selected = Selection.activeGameObject;
        return !EditorApplication.isPlayingOrWillChangePlaymode && selected && selected.GetComponentInParent<MapRoot>();
    }

    [MenuItem(MenuPath)]
    private static void BakeSelection()
    {
        var root = Selection.activeGameObject.GetComponentInParent<MapRoot>();
        string scenePath = root.gameObject.scene.path;
        if (Path.GetExtension(scenePath) != ".unity" || !scenePath.StartsWith(RootFolder + "/", StringComparison.Ordinal))
            throw new InvalidOperationException("Save the map scene under Assets/RkdaTest before baking.");

        var group = root.transform.Find(GroupName);
        var floor = group ? group.Find(FloorName).GetComponent<MeshRenderer>() : null;
        var wall = group ? group.Find(RimName).GetComponent<MeshRenderer>() : null;
        string output = floor
            ? Path.GetDirectoryName(AssetDatabase.GetAssetPath(floor.GetComponent<MeshFilter>().sharedMesh))
            : BakedFloorFolder + "/" + root.gameObject.scene.name;
        var floorMaterials = floor ? floor.sharedMaterials : new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Floor_v2.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Floor_Edge_v2.mat")
        };
        var wallMaterial = wall ? wall.sharedMaterial : AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);
        Bake(root, floorMaterials[0], floorMaterials[1], wallMaterial, output);
    }

    public static GameObject Bake(MapRoot root, Material surface, Material edge, Material wall, string outputFolder)
    {
        if (!root || !root.gameObject.scene.IsValid() || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Bake a MapRoot in an open scene in Edit Mode.");
        if (!surface || !edge || !wall)
            throw new ArgumentException("Assign the floor surface, floor edge and descending wall materials.");
        outputFolder = outputFolder?.Replace('\\', '/').TrimEnd('/');
        if (string.IsNullOrEmpty(outputFolder) || !outputFolder.StartsWith(BakedFloorFolder + "/", StringComparison.Ordinal) ||
            outputFolder.Contains("/../") || outputFolder.EndsWith("/..", StringComparison.Ordinal))
            throw new ArgumentException("Save generated floor meshes in a folder under " + BakedFloorFolder + ".", nameof(outputFolder));

        var data = new SerializedObject(root);
        var grid = data.FindProperty("_grid").objectReferenceValue as Grid;
        var tiles = data.FindProperty("_objectTilemap").objectReferenceValue as Tilemap;
        var bounds = data.FindProperty("_cellBounds").boundsIntValue;
        var border = AssetDatabase.LoadAssetAtPath<TileBase>(BorderPath);
        if (!grid || !tiles || !border || bounds.size.z != 1 || grid.cellLayout != GridLayout.CellLayout.Rectangle)
            throw new InvalidOperationException("The MapRoot must reference a rectangular Grid, its object Tilemap and a one-layer map range.");

        var group = root.transform.Find(GroupName);
        if (group && (group.childCount != 2 || !IsGeneratedPart(group.Find(FloorName)) || !IsGeneratedPart(group.Find(RimName))))
            throw new InvalidOperationException("The Baked floor group already contains unexpected objects.");

        string floorPath = outputFolder + "/Floor.asset";
        string rimPath = outputFolder + "/DescendingRim.asset";
        var existingFloor = FindGeneratedMesh(floorPath);
        var existingRim = FindGeneratedMesh(rimPath);
        Vector3 origin = grid.CellToWorld(Vector3Int.zero);
        Vector3 xAxis = grid.CellToWorld(Vector3Int.right) - origin;
        Vector3 yAxis = grid.CellToWorld(Vector3Int.up) - origin;
        Vector3 up = Vector3.Cross(yAxis, xAxis).normalized;
        if (up.sqrMagnitude < .5f)
            throw new InvalidOperationException("The Grid axes do not define a board plane.");
        float tileWidth = xAxis.magnitude;

        var occupiedFloor = new HashSet<Vector3Int>();
        foreach (var cell in bounds.allPositionsWithin)
            if (tiles.GetTile(cell) != border)
                occupiedFloor.Add(cell);

        var floor = new QuadMesh(2);
        var rim = new QuadMesh(1);
        Vector3 lip = -up * (LipDepth * tileWidth);
        Vector3 slab = -up * (FloorDepth * tileWidth);
        Vector3 bottom = slab - up * (WallDepth * tileWidth);
        int rimFaces = 0;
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

        EnsureFolder(outputFolder);
        var floorMesh = SaveMesh(floor.Create(FloorName), existingFloor, floorPath);
        var rimMesh = SaveMesh(rim.Create(RimName), existingRim, rimPath);
        if (!group)
        {
            group = new GameObject(GroupName).transform;
            group.SetParent(root.transform, false);
        }
        SetPart(group, FloorName, floorMesh, new[] { surface, edge }, shadows: true);
        SetPart(group, RimName, rimMesh, new[] { wall }, shadows: false);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log($"Baked {occupiedFloor.Count} floor cells and {rimFaces} descending wall faces.", group);
        return group.gameObject;

        void AddSide(Vector3 a, Vector3 b, Vector3 outward, float rampColumn)
        {
            floor.Add(root.transform, a, b, b + lip, a + lip, outward, 1);
            floor.Add(root.transform, a + lip, b + lip, b + slab, a + slab, outward, 1);
            rim.Add(root.transform, a + slab, b + slab, b + bottom, a + bottom, outward, 0, rampColumn);
            rimFaces++;
        }
    }

    private static bool IsGeneratedPart(Transform part) =>
        part && part.GetComponent<MeshFilter>() && part.GetComponent<MeshRenderer>();

    private static void SetPart(Transform group, string name, Mesh mesh, Material[] materials, bool shadows)
    {
        Transform part = group.Find(name);
        if (!part)
        {
            part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(group, false);
        }
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.receiveShadows = shadows;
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
        if (!existing)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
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
