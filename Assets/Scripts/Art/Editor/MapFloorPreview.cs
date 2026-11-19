using System;
using System.Collections.Generic;
using System.Linq;
using Pioneer.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

[InitializeOnLoad]
internal static class MapFloorPreview
{
    private const string PreviewName = "Map floor preview";
    private const double DelaySeconds = .1;
    private static readonly Dictionary<MapRoot, Preview> Previews = new Dictionary<MapRoot, Preview>();
    private static double _refreshAt = double.PositiveInfinity;

    static MapFloorPreview()
    {
        EditorApplication.update += Update;
        EditorApplication.hierarchyChanged += RequestRefresh;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorSceneManager.sceneOpened += (_, __) => RequestRefresh();
        EditorSceneManager.sceneClosed += _ => RequestRefresh();
        ObjectChangeEvents.changesPublished += OnObjectChanges;
        Tilemap.tilemapTileChanged += (_, __) => RequestRefresh();
        Undo.undoRedoPerformed += RequestRefresh;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        RequestRefresh();
    }

    internal static void RequestRefresh()
    {
        if (MapFloorBaker.IsEditing)
            _refreshAt = EditorApplication.timeSinceStartup + DelaySeconds;
    }

    private static void OnObjectChanges(ref ObjectChangeEventStream changes)
    {
        for (int i = 0; i < changes.length; i++)
        {
            switch (changes.GetEventType(i))
            {
                case ObjectChangeKind.ChangeGameObjectStructure:
                case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    RequestRefresh();
                    return;
                case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    changes.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                    var obj = EditorUtility.InstanceIDToObject(change.instanceId);
                    if (obj is MapRoot || obj is MapArt || obj is Grid || obj is Tilemap || obj is Transform)
                    {
                        RequestRefresh();
                        return;
                    }
                    break;
            }
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Clear();
        if (state == PlayModeStateChange.EnteredEditMode) RequestRefresh();
    }

    private static void Update()
    {
        if (!MapFloorBaker.IsEditing || EditorApplication.timeSinceStartup < _refreshAt) return;
        _refreshAt = double.PositiveInfinity;

        var active = new HashSet<MapRoot>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            foreach (var root in MapFloorBaker.FindMaps(scene))
            {
                if (!MapFloorBaker.UsesArt(root)) continue;
                active.Add(root);
                try
                {
                    Refresh(root);
                }
                catch (Exception error)
                {
                    Remove(root);
                    Debug.LogWarning("Cannot preview the map floor: " + error.Message, root);
                }
            }
        }

        foreach (var root in Previews.Keys.Where(root => !active.Contains(root)).ToArray())
            Remove(root);
    }

    private static void Refresh(MapRoot root)
    {
        if (!MapFloorBaker.TryReadShape(root, out var shape))
        {
            Remove(root);
            return;
        }

        var baked = MapFloorBaker.BakedGroup(root);
        if (!Previews.TryGetValue(root, out var preview) || !preview.Group)
        {
            Remove(root);
            var group = new GameObject(PreviewName) { hideFlags = HideFlags.HideAndDontSave };
            group.transform.SetParent(root.transform, false);
            if (baked)
            {
                group.transform.localPosition = baked.localPosition;
                group.transform.localRotation = baked.localRotation;
                group.transform.localScale = baked.localScale;
            }
            preview = new Preview(group.transform);
            Previews.Add(root, preview);
        }

        bool shapeChanged = preview.Shape == null || !preview.Shape.Matches(shape);
        if (shapeChanged)
        {
            var meshes = MapFloorBaker.BuildMeshes(root, shape);
            meshes.Floor.hideFlags = meshes.Rim.hideFlags = HideFlags.HideAndDontSave;
            preview.DestroyMeshes();
            preview.Shape = shape;
            preview.Meshes = meshes;
        }

        CopyAppearance(preview.Group, baked, MapFloorBaker.FloorName, preview.Meshes.Floor);
        CopyAppearance(preview.Group, baked, MapFloorBaker.RimName, preview.Meshes.Rim);
        preview.HideBaked(baked);
        if (shapeChanged)
        {
            MapArtPreview.RequestRefresh();
            SceneView.RepaintAll();
        }
    }

    private static void CopyAppearance(Transform group, Transform baked, string name, Mesh mesh)
    {
        var renderer = MapFloorBaker.SetPart(group, name, mesh, null);
        var source = baked ? baked.Find(name).GetComponent<MeshRenderer>() : null;
        var materials = source ? source.sharedMaterials : MapFloorBaker.DefaultMaterials(name);
        if (!renderer.sharedMaterials.SequenceEqual(materials)) renderer.sharedMaterials = materials;
        var shadows = name == MapFloorBaker.FloorName;
        var casting = source ? source.shadowCastingMode : shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (renderer.shadowCastingMode != casting) renderer.shadowCastingMode = casting;
        bool receiving = source ? source.receiveShadows : shadows;
        if (renderer.receiveShadows != receiving) renderer.receiveShadows = receiving;
        if (!source) return;

        if (renderer.gameObject.layer != source.gameObject.layer) renderer.gameObject.layer = source.gameObject.layer;
        if (renderer.transform.localPosition != source.transform.localPosition)
            renderer.transform.localPosition = source.transform.localPosition;
        if (renderer.transform.localRotation != source.transform.localRotation)
            renderer.transform.localRotation = source.transform.localRotation;
        if (renderer.transform.localScale != source.transform.localScale)
            renderer.transform.localScale = source.transform.localScale;
        if (renderer.enabled != source.enabled) renderer.enabled = source.enabled;
    }

    internal static bool TryGetMeshes(MapRoot root, MapFloorBaker.FloorShape shape, out (Mesh Floor, Mesh Rim) meshes)
    {
        if (Previews.TryGetValue(root, out var preview) && preview.Group && preview.Shape != null &&
            preview.Meshes.Floor && preview.Meshes.Rim && preview.Shape.Matches(shape))
        {
            meshes = preview.Meshes;
            return true;
        }
        meshes = default;
        return false;
    }

    private static void Remove(MapRoot root)
    {
        if (!Previews.TryGetValue(root, out var preview)) return;
        Previews.Remove(root);
        preview.RestoreBaked();
        if (preview.Group) Object.DestroyImmediate(preview.Group.gameObject);
        preview.DestroyMeshes();
    }

    private static void Clear()
    {
        foreach (var root in Previews.Keys.ToArray()) Remove(root);
        _refreshAt = double.PositiveInfinity;
    }

    private sealed class Preview
    {
        public readonly Transform Group;
        public MapFloorBaker.FloorShape Shape;
        public (Mesh Floor, Mesh Rim) Meshes;
        private Transform _hiddenGroup;
        private readonly Dictionary<MeshRenderer, bool> _originalVisibility = new Dictionary<MeshRenderer, bool>();

        public Preview(Transform group)
        {
            Group = group;
        }

        public void HideBaked(Transform baked)
        {
            if (_hiddenGroup == baked) return;
            RestoreBaked();
            if (!baked) return;

            _hiddenGroup = baked;
            foreach (var renderer in baked.GetComponentsInChildren<MeshRenderer>(true))
            {
                _originalVisibility.Add(renderer, renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }
        }

        public void RestoreBaked()
        {
            foreach (var entry in _originalVisibility)
                if (entry.Key) entry.Key.forceRenderingOff = entry.Value;
            _originalVisibility.Clear();
            _hiddenGroup = null;
        }

        public void DestroyMeshes()
        {
            if (Meshes.Floor) Object.DestroyImmediate(Meshes.Floor);
            if (Meshes.Rim) Object.DestroyImmediate(Meshes.Rim);
        }
    }
}
