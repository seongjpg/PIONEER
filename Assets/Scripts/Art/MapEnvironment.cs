using System;
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class MapEnvironment : MonoBehaviour
{
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private static readonly int RimColorProperty = Shader.PropertyToID("_EnvironmentGroundColor");
    private static readonly int BackgroundBaseProperty = Shader.PropertyToID("_BackgroundBase");
    private static readonly int BackgroundLightProperty = Shader.PropertyToID("_BackgroundLight");
    private static readonly int GroundTintProperty = Shader.PropertyToID("_GroundTint");
    private static readonly int StageGlowProperty = Shader.PropertyToID("_StageGlow");
    private const CameraEvent BackgroundEvent = CameraEvent.BeforeForwardAlpha;

    [Tooltip("The main directional light in this environment prefab.")]
    [SerializeField] private Light _keyLight;
    [SerializeField] private Color _sky = new Color(.68f, .70f, .77f);
    [SerializeField] private Color _equator = new Color(.49f, .45f, .51f);
    [SerializeField] private Color _ground = new Color(.35f, .31f, .34f);

    [Header("Environment Colors")]
    [SerializeField] private bool _useEnvironmentColors;
    [SerializeField, ColorUsage(false), FormerlySerializedAs("_backgroundTop"), Tooltip("Tint of the darker backdrop around the board.")]
    private Color _backgroundBase = new Color(.25f, .22f, .31f);
    [SerializeField, ColorUsage(false), FormerlySerializedAs("_backgroundBottom"), Tooltip("Tint of the soft light behind the board.")]
    private Color _backgroundLight = new Color(.25f, .22f, .31f);
    [SerializeField, ColorUsage(false), Tooltip("The board edge and fading rim under the playing surface.")]
    private Color _groundColor = new Color32(98, 70, 86, 255);
    [SerializeField, ColorUsage(false), Tooltip("The top of the baked floor, including its grid texture.")]
    private Color _floorColor = new Color32(229, 172, 144, 255);
    [SerializeField, HideInInspector] private Shader _backgroundShader;

    private Camera _view;
    private MapRoot _map;
    private bool _applied;
    private AmbientMode _previousMode;
    private Color _previousSky, _previousEquator, _previousGround;
    private float _previousAmbientIntensity;
    private Light _previousSun;
    private bool _previousFog;
    private ShadowQuality _previousShadows;
    private ShadowResolution _previousResolution;
    private float _previousDistance;
    private int _previousPixelLights;
    private ShadowCastingMode _previousFloorCasting;
    private MeshRenderer _floor;
    private readonly List<Light> _suspended = new List<Light>();
    private MapAppearanceBinding _lighting;
    private Action _restoreColors;
    private bool _colorsDirty;

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject) && _keyLight)
            _lighting = new MapAppearanceBinding(gameObject.scene, ApplyToMap);
    }

    private Action ApplyToMap(MapRoot map, Camera view)
    {
        // Keep the existing first-active-rig rule for scenes containing more than one prefab.
        foreach (var root in map.gameObject.scene.GetRootGameObjects())
            foreach (var environment in root.GetComponentsInChildren<MapEnvironment>())
                if (environment.isActiveAndEnabled && environment._keyLight)
                {
                    if (environment != this) return null;
                    Apply(map, view);
                    return Release;
                }
        return null;
    }

    private void Apply(MapRoot map, Camera view)
    {
        _map = map;
        _view = view;
        _applied = true;
        _previousMode = RenderSettings.ambientMode;
        _previousSky = RenderSettings.ambientSkyColor;
        _previousEquator = RenderSettings.ambientEquatorColor;
        _previousGround = RenderSettings.ambientGroundColor;
        _previousAmbientIntensity = RenderSettings.ambientIntensity;
        _previousSun = RenderSettings.sun;
        _previousFog = RenderSettings.fog;
        _previousShadows = QualitySettings.shadows;
        _previousResolution = QualitySettings.shadowResolution;
        _previousDistance = QualitySettings.shadowDistance;
        _previousPixelLights = QualitySettings.pixelLightCount;

        SuspendDirectionalLights(gameObject.scene);
        if (view.gameObject.scene != gameObject.scene) SuspendDirectionalLights(view.gameObject.scene);
        var surface = map.transform.Find("Baked floor/Floor");
        if (surface && surface.TryGetComponent(out _floor))
        {
            _previousFloorCasting = _floor.shadowCastingMode;
            _floor.shadowCastingMode = ShadowCastingMode.Off;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = _sky;
        RenderSettings.ambientEquatorColor = _equator;
        RenderSettings.ambientGroundColor = _ground;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;
        RenderSettings.sun = _keyLight;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = (ShadowResolution)Mathf.Max((int)_previousResolution, (int)ShadowResolution.High);
        QualitySettings.pixelLightCount = Mathf.Max(_previousPixelLights, 2);
        ApplyColors();
        FitShadowDistance(view);
        Camera.onPreCull += FitShadowDistance;
    }

    private void OnValidate() => _colorsDirty = true;

    private void LateUpdate()
    {
        if (_applied && _colorsDirty) ApplyColors();
    }

    private void ApplyColors()
    {
        _colorsDirty = false;
        _restoreColors?.Invoke();
        _restoreColors = null;
        if (!_useEnvironmentColors) return;

        var surface = OverrideColor(_floor, 0, ColorProperty, _floorColor);
        var edge = OverrideColor(_floor, 1, ColorProperty, _groundColor);
        var rim = _map.transform.Find("Baked floor/Descending rim");
        var ground = rim ? OverrideColor(rim.GetComponent<MeshRenderer>(), 0, RimColorProperty, _groundColor) : null;
        var background = ApplyBackdrop();
        _restoreColors = () =>
        {
            background?.Invoke();
            ground?.Invoke();
            edge?.Invoke();
            surface?.Invoke();
        };
    }

    private static Action OverrideColor(Renderer renderer, int slot, int property, Color color)
    {
        if (!renderer) return null;
        var materials = renderer.sharedMaterials;
        if (slot >= materials.Length || !materials[slot] || !materials[slot].HasProperty(property)) return null;

        var previous = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(previous, slot);
        var block = new MaterialPropertyBlock();
        if (previous.isEmpty) renderer.GetPropertyBlock(block);
        else renderer.GetPropertyBlock(block, slot);
        color.a = 1f;
        block.SetColor(property, color);
        renderer.SetPropertyBlock(block, slot);
        return () =>
        {
            if (renderer) renderer.SetPropertyBlock(previous.isEmpty ? null : previous, slot);
        };
    }

    private Action ApplyBackdrop()
    {
        if (!_backgroundShader) return null;
        var view = _view;
        var material = new Material(_backgroundShader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor(BackgroundBaseProperty, _backgroundBase);
        material.SetColor(BackgroundLightProperty, _backgroundLight);
        material.SetColor(GroundTintProperty, _groundColor);

        void UpdateGlow(Camera camera)
        {
            if (camera != view) return;
            Bounds board = _floor ? _floor.bounds : _map.GetWorldBounds();
            material.SetVector(StageGlowProperty, ProjectStageGlow(view, board));
        }

        UpdateGlow(view);
        Camera.onPreCull += UpdateGlow;

        // Draw at far depth after the skybox so only the camera background is replaced.
        var commands = new CommandBuffer { name = "Map environment backdrop" };
        commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
        view.AddCommandBuffer(BackgroundEvent, commands);
        return () =>
        {
            Camera.onPreCull -= UpdateGlow;
            if (view) view.RemoveCommandBuffer(BackgroundEvent, commands);
            commands.Release();
            Destroy(material);
        };
    }

    private static Vector4 ProjectStageGlow(Camera view, Bounds board)
    {
        Vector3 center = view.WorldToViewportPoint(board.center);
        Vector3 min = board.min;
        Vector3 max = board.max;
        Vector2 extent = Vector2.zero;
        for (int corner = 0; corner < 4; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? min.x : max.x,
                (corner & 2) == 0 ? min.y : max.y, board.center.z);
            Vector3 projected = view.WorldToViewportPoint(point);
            extent.x = Mathf.Max(extent.x, Mathf.Abs(projected.x - center.x));
            extent.y = Mathf.Max(extent.y, Mathf.Abs(projected.y - center.y));
        }

        // Let the light fall slightly below the playing surface and past the edge of the board.
        float radiusX = Mathf.Clamp(extent.x * 1.4f + 0.18f, 0.42f, 0.76f);
        float radiusY = Mathf.Clamp(extent.y * 1.55f + 0.22f, 0.54f, 0.88f);
        return new Vector4(center.x, center.y - Mathf.Min(extent.y * 0.26f, 0.12f), radiusX, radiusY);
    }

    private void SuspendDirectionalLights(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var light in root.GetComponentsInChildren<Light>())
                if (light.isActiveAndEnabled && light.type == LightType.Directional && !light.transform.IsChildOf(transform))
                {
                    _suspended.Add(light);
                    light.enabled = false;
                }
    }

    private void FitShadowDistance(Camera view)
    {
        if (view != _view) return;
        // MapRoot's XY board can be much wider than the current view after a pinch or pan.
        var board = _map.transform;
        var plane = new Plane(-board.forward, board.position);
        float depth = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            var ray = view.ViewportPointToRay(new Vector3(corner & 1, corner >> 1, 0));
            if (plane.Raycast(ray, out float hit))
                depth = Mathf.Max(depth, Vector3.Dot(ray.GetPoint(hit) - view.transform.position, view.transform.forward));
        }
        if (depth <= 0f) return;
        float distance = Mathf.Clamp(Mathf.Ceil(depth) + 3f, view.nearClipPlane, view.farClipPlane);
        if (!Mathf.Approximately(QualitySettings.shadowDistance, distance)) QualitySettings.shadowDistance = distance;
    }

    private void OnDisable()
    {
        _lighting?.Dispose();
        _lighting = null;
    }

    private void Release()
    {
        if (!_applied) return;
        _applied = false;
        Camera.onPreCull -= FitShadowDistance;
        _restoreColors?.Invoke();
        _restoreColors = null;
        if (gameObject.scene == SceneManager.GetActiveScene())
        {
            RenderSettings.ambientMode = _previousMode;
            RenderSettings.ambientSkyColor = _previousSky;
            RenderSettings.ambientEquatorColor = _previousEquator;
            RenderSettings.ambientGroundColor = _previousGround;
            RenderSettings.ambientIntensity = _previousAmbientIntensity;
            RenderSettings.sun = _previousSun;
            RenderSettings.fog = _previousFog;
        }
        if (_floor) _floor.shadowCastingMode = _previousFloorCasting;
        foreach (var light in _suspended)
            if (light) light.enabled = true;
        _suspended.Clear();
        QualitySettings.shadows = _previousShadows;
        QualitySettings.shadowResolution = _previousResolution;
        QualitySettings.shadowDistance = _previousDistance;
        QualitySettings.pixelLightCount = _previousPixelLights;
        _floor = null;
        _map = null;
        _view = null;
    }
}
