using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MapArtPreview
{
    private static readonly List<PreviewSlot> Slots = new List<PreviewSlot>();
    private static bool _queued;

    private struct PreviewSlot
    {
        public Renderer Renderer;
        public int Index;
        public MaterialPropertyBlock Previous;
    }

    static MapArtPreview()
    {
        EditorApplication.hierarchyChanged += RequestRefresh;
        EditorApplication.projectChanged += RequestRefresh;
        Undo.undoRedoPerformed += RequestRefresh;
        ObjectChangeEvents.changesPublished += OnPropertiesChanged;
        EditorSceneManager.sceneSaving += BindObjectTilemaps;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload += Restore;
        RequestRefresh();
    }

    public static void RequestRefresh()
    {
        if (_queued || EditorApplication.isPlayingOrWillChangePlaymode) return;
        _queued = true;
        EditorApplication.delayCall += Refresh;
    }

    private static void OnPropertiesChanged(ref ObjectChangeEventStream changes)
    {
        for (int i = 0; i < changes.length; i++)
        {
            int instanceId;
            switch (changes.GetEventType(i))
            {
                case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    changes.GetChangeGameObjectOrComponentPropertiesEvent(i, out var componentChange);
                    instanceId = componentChange.instanceId;
                    break;
                case ObjectChangeKind.ChangeAssetObjectProperties:
                    changes.GetChangeAssetObjectPropertiesEvent(i, out var assetChange);
                    instanceId = assetChange.instanceId;
                    break;
                default:
                    continue;
            }
            var changed = EditorUtility.InstanceIDToObject(instanceId);
            if (!(changed is MapArt || changed is MapTheme || changed is Material ||
                changed is GameObject root && EditorUtility.IsPersistent(root) && root.GetComponent<MapTheme>())) continue;
            RequestRefresh();
            return;
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) Restore();
        if (change == PlayModeStateChange.EnteredEditMode) RequestRefresh();
    }

    private static void BindObjectTilemaps(Scene scene, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var art in root.GetComponentsInChildren<MapArt>(true))
            {
                var data = new SerializedObject(art);
                var property = data.FindProperty("_objectTilemap");
                var tilemap = art.EditorObjectTilemap();
                if (property.objectReferenceValue == tilemap) continue;
                property.objectReferenceValue = tilemap;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(art);
            }
    }

    private static void Refresh()
    {
        _queued = false;
        Restore();
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var materials = new List<Material>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var art in root.GetComponentsInChildren<MapArt>(true))
                {
                    if (!art.isActiveAndEnabled || !art.Theme || PrefabStageUtility.GetPrefabStage(art.gameObject) != null) continue;
                    foreach (var renderer in art.GetStaticRenderers())
                    {
                        if (!(renderer is MeshRenderer) || renderer.forceRenderingOff) continue;
                        renderer.GetSharedMaterials(materials);
                        for (int index = 0; index < materials.Count; index++)
                        {
                            var source = materials[index];
                            var target = art.Theme.Resolve(source);
                            if (!source || source == target || source.shader != target.shader) continue;
                            Preview(renderer, index, target);
                        }
                    }
                }
        }
        SceneView.RepaintAll();
    }

    private static void Preview(Renderer renderer, int index, Material target)
    {
        var previous = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(previous, index);
        var preview = new MaterialPropertyBlock();
        if (previous.isEmpty) renderer.GetPropertyBlock(preview);
        else renderer.GetPropertyBlock(preview, index);
        if (target.HasProperty("_Color")) preview.SetColor("_Color", target.GetColor("_Color"));
        if (target.HasProperty("_Tint")) preview.SetColor("_Tint", target.GetColor("_Tint"));
        if (target.HasProperty("_MainTex") && target.GetTexture("_MainTex") is Texture texture)
            preview.SetTexture("_MainTex", texture);

        Slots.Add(new PreviewSlot { Renderer = renderer, Index = index, Previous = previous });
        renderer.SetPropertyBlock(preview, index);
    }

    private static void Restore()
    {
        var materials = new List<Material>();
        foreach (var slot in Slots)
        {
            if (!slot.Renderer) continue;
            slot.Renderer.GetSharedMaterials(materials);
            if (slot.Index < materials.Count)
                slot.Renderer.SetPropertyBlock(slot.Previous.isEmpty ? null : slot.Previous, slot.Index);
        }
        Slots.Clear();
    }
}
