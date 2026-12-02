using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class MapTheme : MonoBehaviour
{
    [Serializable]
    public struct MaterialBinding
    {
        public Material Source;
        public Material Target;
    }

    [SerializeField] private MaterialBinding[] _materials = Array.Empty<MaterialBinding>();
    [Header("Map background")]
    [SerializeField] private bool _overrideBackground;
    [SerializeField] private Color _background = new Color(.25f, .22f, .31f);
    [Tooltip("Hide renderers using this legacy backdrop mesh when the camera supplies the background.")]
    [SerializeField] private Mesh _backdropMesh;

    public IReadOnlyList<MaterialBinding> Materials => _materials;

    public Material Resolve(Material source)
    {
        if (source)
            foreach (var binding in _materials)
                if (binding.Source == source && binding.Target) return binding.Target;
        return source;
    }

    internal Action ApplyBackground(Scene scene, Camera view)
    {
        if (!_overrideBackground || !view) return null;
        var flags = view.clearFlags;
        var color = view.backgroundColor;
        var hidden = new List<MeshRenderer>();
        if (_backdropMesh)
            foreach (var root in scene.GetRootGameObjects())
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh == _backdropMesh && filter.TryGetComponent<MeshRenderer>(out var renderer) &&
                        !renderer.forceRenderingOff)
                    {
                        hidden.Add(renderer);
                        renderer.forceRenderingOff = true;
                    }

        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = _background;
        return () =>
        {
            if (view)
            {
                view.clearFlags = flags;
                view.backgroundColor = color;
            }
            foreach (var renderer in hidden)
                if (renderer) renderer.forceRenderingOff = false;
        };
    }
}
