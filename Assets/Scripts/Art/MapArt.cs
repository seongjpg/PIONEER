using System.Collections.Generic;
using Pioneer.Objects;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

[DisallowMultipleComponent]
[RequireComponent(typeof(MapRoot))]
public sealed class MapArt : MonoBehaviour
{
    private const int InitializationRetries = 8;

    [SerializeField] private MapTheme _theme;
    [SerializeField] private MapAsset _asset;
    [SerializeField, HideInInspector] private Tilemap _objectTilemap;

    public MapTheme Theme => _theme;
    // 서랍 아이콘을 지금 맵의 모델로 찍을 때 쓴다 (ModelIconCache)
    internal MapAsset Asset => _asset;

    private MapRoot _map;
    private MapAppearanceBinding _background;
    private bool _initialize;
    private readonly Dictionary<Vector3Int, int> _pending = new Dictionary<Vector3Int, int>();
    private readonly List<Vector3Int> _cells = new List<Vector3Int>();
    private readonly List<Material> _slots = new List<Material>();
    private readonly Dictionary<Renderer, List<SlotChange>> _changes = new Dictionary<Renderer, List<SlotChange>>();
    private readonly List<Renderer> _destroyed = new List<Renderer>();
    private readonly Dictionary<GridObject, VisualChange> _visualChanges = new Dictionary<GridObject, VisualChange>();
    private readonly List<GridObject> _destroyedObjects = new List<GridObject>();
    private readonly Dictionary<Component, VisualChange> _spawnedVisuals = new Dictionary<Component, VisualChange>();
    private readonly List<Component> _destroyedSpawned = new List<Component>();
    private readonly List<LaserBeam> _beams = new List<LaserBeam>();
    private readonly List<ProjectileController> _projectiles = new List<ProjectileController>();

    private struct SlotChange
    {
        public int Index;
        public Material Source;
        public Material Target;
    }

    private sealed class VisualChange
    {
        public Transform Model;
        public BreakableWallVisual Wall;
        public FunctionModelFeedback Feedback;
        public Transform OffPart;
        public Transform OnPart;
        public Transform WallSparks;
        public Transform SpawnedModel;
        public SpriteRenderer SpriteRenderer;
        public Sprite OriginalSprite;
        public Vector3 OriginalPosition;
        public bool SpriteWasActive;
        public readonly List<Renderer> HiddenRenderers = new List<Renderer>();

        public void Restore()
        {
            if (Model)
            {
                Model.gameObject.SetActive(false);
                Object.Destroy(Model.gameObject);
            }

            if (SpriteRenderer)
            {
                SpriteRenderer.sprite = OriginalSprite;
                SpriteRenderer.transform.localPosition = OriginalPosition;
                SpriteRenderer.gameObject.SetActive(SpriteWasActive);
            }

            foreach (var renderer in HiddenRenderers)
                if (renderer) renderer.forceRenderingOff = false;
        }
    }

#if UNITY_EDITOR
    public Tilemap EditorObjectTilemap()
    {
        var map = new UnityEditor.SerializedObject(GetComponent<MapRoot>());
        return map.FindProperty("_objectTilemap")?.objectReferenceValue as Tilemap;
    }

    private void Reset() => _objectTilemap = EditorObjectTilemap();
#endif

    private void OnEnable()
    {
        if (!Application.IsPlaying(gameObject)) return;
        if (!_theme && !_asset) return;
        _map = GetComponent<MapRoot>();
        if (_theme) _background = new MapAppearanceBinding(gameObject.scene, ApplyBackground);
        if (!_objectTilemap || _objectTilemap.GetComponentInParent<MapRoot>(true) != _map)
        {
            Debug.LogWarning("Save the map with its Object Tilemap assigned before applying map art.", this);
            return;
        }

        Tilemap.tilemapPositionsChanged += OnTilePositionsChanged;
        _initialize = true;
    }

    private System.Action ApplyBackground(MapRoot map, Camera view) =>
        map == _map && _theme ? _theme.ApplyBackground(map.gameObject.scene, view) : null;

    private void OnDisable()
    {
        _background?.Dispose();
        _background = null;
        Tilemap.tilemapPositionsChanged -= OnTilePositionsChanged;
        _initialize = false;
        _pending.Clear();
        foreach (var pair in _changes)
        {
            if (!pair.Key) continue;
            pair.Key.GetSharedMaterials(_slots);
            bool changed = false;
            foreach (var entry in pair.Value)
            {
                if (entry.Index >= _slots.Count || _slots[entry.Index] != entry.Target) continue;
                _slots[entry.Index] = entry.Source;
                changed = true;
            }
            if (changed) pair.Key.SetSharedMaterials(_slots);
        }
        _changes.Clear();

        foreach (var change in _visualChanges.Values) change.Restore();
        _visualChanges.Clear();
        foreach (var change in _spawnedVisuals.Values) change.Restore();
        _spawnedVisuals.Clear();
    }

    private void OnTilePositionsChanged(Tilemap tilemap, NativeArray<Vector3Int> cells)
    {
        if (tilemap != _objectTilemap) return;
        for (int i = 0; i < cells.Length; i++) _pending[cells[i]] = InitializationRetries;
    }

    private void LateUpdate()
    {
        if (_initialize)
        {
            _initialize = false;
            if (_theme)
                foreach (var renderer in GetStaticRenderers()) Apply(renderer);
            foreach (var cell in _map.MapGrid.CellBounds.allPositionsWithin)
            {
                var tile = _objectTilemap.GetTile(cell);
                if (tile is ObjectTile || (tile is ReverseBallTile && _asset && _asset.ReverseBallModel))
                    _pending[cell] = InitializationRetries;
            }
        }
        if (_pending.Count != 0)
        {
            _cells.Clear();
            _cells.AddRange(_pending.Keys);
            foreach (var cell in _cells)
            {
                if (ApplyCell(cell) || _pending[cell] == 0) _pending.Remove(cell);
                else _pending[cell]--;
            }
        }

        if (_visualChanges.Count == 0 && _spawnedVisuals.Count == 0 && _pending.Count == 0) return;
        _destroyed.Clear();
        foreach (var renderer in _changes.Keys)
            if (!renderer) _destroyed.Add(renderer);
        foreach (var renderer in _destroyed) _changes.Remove(renderer);

        _destroyedObjects.Clear();
        foreach (var pair in _visualChanges)
        {
            if (pair.Key) UpdateVisual(pair.Key, pair.Value);
            else _destroyedObjects.Add(pair.Key);
        }
        foreach (var item in _destroyedObjects) _visualChanges.Remove(item);

        _destroyedSpawned.Clear();
        foreach (var instance in _spawnedVisuals.Keys)
            if (!instance) _destroyedSpawned.Add(instance);
        foreach (var instance in _destroyedSpawned) _spawnedVisuals.Remove(instance);
    }

    private bool ApplyCell(Vector3Int cell)
    {
        var source = _objectTilemap.GetTile(cell);
        if (source is ReverseBallTile && _asset && _asset.ReverseBallModel)
        {
            var follower = _objectTilemap.GetInstantiatedObject(cell);
            if (!follower || !follower.TryGetComponent<Pioneer.ReverseBall.ReverseBallController>(out var controller)) return false;
            ApplySpawnedVisual(controller, _asset.ReverseBallModel, 0f);
            return true;
        }
        if (!(source is ObjectTile tile) || !tile.ObjectPrefab) return true;
        var instance = _objectTilemap.GetInstantiatedObject(cell);
        if (!instance || !instance.TryGetComponent<GridObject>(out var item) || _map.GetObjectAt(cell) != item)
            return false;

        ApplyVisual(item, tile);
        if (_theme)
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) Apply(renderer);
        return true;
    }

    private void ApplyVisual(GridObject item, ObjectTile tile)
    {
        if (!_asset || _visualChanges.ContainsKey(item) || !_asset.TryGetVisual(tile, out var binding))
            return;

        var model = binding.Model;
        var modelParent = item.transform;
        var spriteTransform = string.IsNullOrEmpty(binding.SpriteRendererPath)
            ? null
            : item.transform.Find(binding.SpriteRendererPath);
        var sprite = spriteTransform ? spriteTransform.GetComponent<SpriteRenderer>() : null;
        if (model)
        {
            if (model.GetComponentInChildren<MonoBehaviour>(true) ||
                model.GetComponentInChildren<Collider>(true) ||
                model.GetComponentInChildren<Collider2D>(true))
            {
                Debug.LogWarning($"Map Asset model '{model.name}' must contain only visual components.", _asset);
                return;
            }

            if (!string.IsNullOrEmpty(binding.ModelPart) && !model.Find(binding.ModelPart))
            {
                Debug.LogWarning($"Map Asset model '{model.name}' does not contain '{binding.ModelPart}'.", _asset);
                return;
            }

            if (!string.IsNullOrEmpty(binding.ModelOnPart) &&
                (string.IsNullOrEmpty(binding.ModelPart) || !model.Find(binding.ModelOnPart)))
                return;

            if (!string.IsNullOrEmpty(binding.ModelParentPath))
            {
                modelParent = item.transform.Find(binding.ModelParentPath);
                if (!modelParent) return;
            }

            var material = binding.ModelMaterial;
            if (material.Material)
            {
                var part = string.IsNullOrEmpty(material.RendererPath) ? model : model.Find(material.RendererPath);
                if (!part || !part.TryGetComponent<Renderer>(out var renderer) ||
                    material.Slot < 0 || material.Slot >= renderer.sharedMaterials.Length)
                {
                    Debug.LogWarning($"Map Asset model '{model.name}' has no material slot {material.Slot} on '{material.RendererPath}'.", _asset);
                    return;
                }
            }
        }
        else if (!sprite) return;

        var renderers = item.GetComponentsInChildren<Renderer>(true);
        var change = new VisualChange();
        if (model)
        {
            change.Model = Instantiate(model, modelParent, false);
            change.Model.localPosition += binding.ModelOffset;
            var angles = binding.ModelEulerOffset;
            // Apply the map-plane turn after leveling the model against the grid.
            change.Model.localRotation = Quaternion.AngleAxis(angles.z, Vector3.forward) *
                Quaternion.Euler(angles.x, angles.y, 0) * change.Model.localRotation;
            change.SpawnedModel = binding.SpawnedModel;
            if (item is BreakableWallObject && binding.ModelPart == "Durability_3")
                change.Wall = BreakableWallVisual.Bind(change.Model, tile.ObjectPrefab is BreakableWallObject originalWall ? originalWall.RemainingHits : 3);
            if (change.Wall == null && !string.IsNullOrEmpty(binding.ModelPart))
            {
                change.OffPart = change.Model.Find(binding.ModelPart);
                if (item is LaserObject)
                    change.WallSparks = change.OffPart.Find("Wall Sparks");
                if (!string.IsNullOrEmpty(binding.ModelOnPart))
                {
                    change.OnPart = change.Model.Find(binding.ModelOnPart);
                    change.OnPart.localPosition += binding.ModelOnPartOffset;
                }

                foreach (var renderer in change.Model.GetComponentsInChildren<Renderer>(true))
                {
                    bool inSelectedPart = renderer.transform.IsChildOf(change.OffPart) ||
                        (change.OnPart && renderer.transform.IsChildOf(change.OnPart));
                    bool omitted = !string.IsNullOrEmpty(binding.OmittedModelPrefix) &&
                        renderer.name.StartsWith(binding.OmittedModelPrefix, System.StringComparison.Ordinal);
                    if (!inSelectedPart || omitted) renderer.forceRenderingOff = true;
                }
                change.OffPart.gameObject.SetActive(true);
            }

            var material = binding.ModelMaterial;
            if (material.Material)
            {
                var part = string.IsNullOrEmpty(material.RendererPath) ? change.Model : change.Model.Find(material.RendererPath);
                var renderer = part.GetComponent<Renderer>();
                var materials = renderer.sharedMaterials;
                materials[material.Slot] = material.Material;
                renderer.sharedMaterials = materials;
            }
        }
        else
        {
            change.SpriteRenderer = sprite;
            change.OriginalSprite = sprite.sprite;
            change.OriginalPosition = sprite.transform.localPosition;
            change.SpriteWasActive = sprite.gameObject.activeSelf;
            // Keep the renderer that the star uses to display its collection state.
            sprite.sprite = binding.Sprite;
            var position = change.OriginalPosition;
            position.z = binding.SpriteZ;
            sprite.transform.localPosition = position;
            sprite.gameObject.SetActive(true);
        }

        var beamEndFade = (item as LaserObject)?.BeamEndFade;
        foreach (var renderer in renderers)
        {
            if (renderer == sprite || renderer == beamEndFade || renderer.forceRenderingOff) continue;
            if (change.SpawnedModel && (renderer.GetComponentInParent<LaserBeam>() ||
                                       renderer.GetComponentInParent<ProjectileController>()))
                continue;
            renderer.forceRenderingOff = true;
            change.HiddenRenderers.Add(renderer);
        }
        if (item is Trigger gate && change.Model && _asset.TriggerStarTile &&
            _asset.TryGetVisual(_asset.TriggerStarTile, out var content) &&
            change.Model.Find("NF_F18_State_None") is Transform shell)
            TriggerPadVisual.Bind(gate, shell, content.Model, content.ModelOffset, content.ModelEulerOffset, _theme);
        if (change.Model) change.Feedback = FunctionModelFeedback.Bind(item, change.Model);
        _visualChanges.Add(item, change);
    }

    private void UpdateVisual(GridObject item, VisualChange change)
    {
        if (!change.Model) return;
        change.Feedback?.Refresh();
        if (change.OnPart)
        {
            bool isOn = item switch
            {
                SwitchObject state => state.IsOn,
                ToggleBlockObject state => state.IsOn,
                ShiftBlockObject state => state.IsOn,
                LaserObject state => state.IsOn,
                _ => false
            };
            if (change.OffPart.gameObject.activeSelf == isOn)
                change.OffPart.gameObject.SetActive(!isOn);
            if (change.OnPart.gameObject.activeSelf != isOn)
                change.OnPart.gameObject.SetActive(isOn);
        }

        var sparks = change.WallSparks;
        if (sparks && item is LaserObject laser)
        {
            var contact = laser.BeamContactPoint;
            if (contact is Vector3 point)
            {
                point.z = sparks.position.z; // Keep the spark height above the board.
                if (sparks.position != point) sparks.position = point;
            }
            if (sparks.gameObject.activeSelf != contact.HasValue)
                sparks.gameObject.SetActive(contact.HasValue);
        }

        if (item is BreakableWallObject wall)
        {
            if (change.Wall != null) change.Wall.Show(wall.RemainingHits);
            else if (change.Model.gameObject.activeSelf != wall.IsSolid)
                change.Model.gameObject.SetActive(wall.IsSolid);
        }
        if (!change.SpawnedModel) return;

        if (item is LaserObject)
        {
            item.GetComponentsInChildren(false, _beams);
            foreach (var beam in _beams) ApplySpawnedVisual(beam, change.SpawnedModel, 0);
        }
        else if (item is ShootingBlockObject)
        {
            item.GetComponentsInChildren(false, _projectiles);
            foreach (var projectile in _projectiles)
            {
                if (_spawnedVisuals.ContainsKey(projectile)) continue;
                change.Feedback?.PressButton();
                Vector3 direction = projectile.transform.position - item.transform.position;
                float turn = Mathf.Round(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg / 90f) * 90f;
                ApplySpawnedVisual(projectile, change.SpawnedModel, turn);
            }
        }
    }

    private void ApplySpawnedVisual(Component instance, Transform prefab, float turn)
    {
        if (_spawnedVisuals.ContainsKey(instance)) return;
        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        var change = new VisualChange { Model = Instantiate(prefab, instance.transform, false) };
        change.Model.localRotation = Quaternion.AngleAxis(turn, Vector3.forward) * change.Model.localRotation;
        foreach (var renderer in renderers)
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            change.HiddenRenderers.Add(renderer);
        }
        if (_theme)
            foreach (var renderer in change.Model.GetComponentsInChildren<Renderer>(true)) Apply(renderer);
        _spawnedVisuals.Add(instance, change);
    }

    public IEnumerable<Renderer> GetStaticRenderers()
    {
        var scene = gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded) yield break;

        var map = GetComponent<MapRoot>();
        var roots = scene.GetRootGameObjects();
        int mapCount = 0;
        foreach (var root in roots) mapCount += root.GetComponentsInChildren<MapRoot>(true).Length;
        foreach (var root in roots)
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var owner = renderer.GetComponentInParent<MapRoot>(true);
                if (owner ? owner != map : mapCount != 1) continue;
                if (!renderer.GetComponentInParent<GridObject>(true)) yield return renderer;
            }
    }

    private void Apply(Renderer renderer)
    {
        renderer.GetSharedMaterials(_slots);
        bool changed = false;
        _changes.TryGetValue(renderer, out var entries);
        for (int index = 0; index < _slots.Count; index++)
        {
            int recorded = entries?.FindIndex(entry => entry.Index == index) ?? -1;
            Material source = _slots[index];
            if (recorded >= 0 && source == entries[recorded].Target) continue;
            Material target = _theme.Resolve(source);
            if (source == target) continue;

            if (entries == null)
                _changes.Add(renderer, entries = new List<SlotChange>());
            var change = new SlotChange { Index = index, Source = source, Target = target };
            if (recorded < 0) entries.Add(change);
            else entries[recorded] = change;
            _slots[index] = target;
            changed = true;
        }
        if (changed) renderer.SetSharedMaterials(_slots);
    }
}
