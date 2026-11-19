using System;
using System.Collections.Generic;
using UnityEngine;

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

    public IReadOnlyList<MaterialBinding> Materials => _materials;

    public Material Resolve(Material source)
    {
        if (source)
            foreach (var binding in _materials)
                if (binding.Source == source && binding.Target) return binding.Target;
        return source;
    }
}
