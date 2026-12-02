using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class MapEnvironment : MonoBehaviour
{
    [Tooltip("The main directional light in this environment prefab.")]
    [SerializeField] private Light _keyLight;
    [SerializeField] private Color _sky = new Color(.68f, .70f, .77f);
    [SerializeField] private Color _equator = new Color(.49f, .45f, .51f);
    [SerializeField] private Color _ground = new Color(.35f, .31f, .34f);

    private Camera _view;
    private Transform _map;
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

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject) && _keyLight)
            _lighting = new MapAppearanceBinding(gameObject.scene, ApplyToMap);
    }

    private System.Action ApplyToMap(MapRoot map, Camera view)
    {
        // Keep the existing first-active-rig rule for scenes containing more than one prefab.
        foreach (var root in map.gameObject.scene.GetRootGameObjects())
            foreach (var environment in root.GetComponentsInChildren<MapEnvironment>())
                if (environment.isActiveAndEnabled && environment._keyLight)
                {
                    if (environment != this) return null;
                    Apply(map.transform, view);
                    return Release;
                }
        return null;
    }

    private void Apply(Transform map, Camera view)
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
        var surface = map.Find("Baked floor/Floor");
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
        FitShadowDistance(view);
        Camera.onPreCull += FitShadowDistance;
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
        var plane = new Plane(-_map.forward, _map.position);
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
