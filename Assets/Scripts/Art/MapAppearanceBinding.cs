using System;
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

// A scene owns its camera and lighting overrides for as long as its map is current.
internal sealed class MapAppearanceBinding : IDisposable
{
    private readonly Scene _scene;
    private readonly Func<MapRoot, Camera, Action> _apply;
    private MapLoader _loader;
    private CameraController _camera;
    private Action _restore;

    internal MapAppearanceBinding(Scene scene, Func<MapRoot, Camera, Action> apply)
    {
        _scene = scene;
        _apply = apply;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        ConnectToLoader();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ConnectToLoader();

    private void ConnectToLoader()
    {
        if (_loader) return;
        _loader = UnityEngine.Object.FindFirstObjectByType<MapLoader>();
        if (!_loader) return;

        _loader.MapLoaded += OnMapLoaded;
        OnMapLoaded(_loader.CurrentMap);
    }

    private void OnMapLoaded(MapRoot map)
    {
        if (!map || map.gameObject.scene != _scene || SceneManager.GetActiveScene() != _scene) return;
        Restore();
        if (!_camera)
            foreach (var root in _loader.gameObject.scene.GetRootGameObjects())
            {
                _camera = root.GetComponentInChildren<CameraController>();
                if (_camera) break;
            }
        if (_camera && _camera.Camera) _restore = _apply(map, _camera.Camera);
    }

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        if (previous == _scene) Restore();
    }

    private void Restore()
    {
        _restore?.Invoke();
        _restore = null;
    }

    public void Dispose()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        if (_loader) _loader.MapLoaded -= OnMapLoaded;
        Restore();
    }
}
