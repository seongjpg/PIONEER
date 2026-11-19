using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class SharedColorTheme : ScriptableObject
{
    public enum Role { Floor, FloorEdge, WallCap, WallBody, ReflectorBody, ReflectorTrack, ReflectorGuide }

    [Serializable]
    public struct MaterialBinding
    {
        public Material Material;
        public Role Role;
    }

    [Header("Floor, walls and reflectors")]
    public Color Floor;
    public Color FloorEdge;
    public Color WallCap;
    public Color WallBody;
    public Color ReflectorBody;
    public Color ReflectorTrack;
    public Color ReflectorGuide;

    [Header("Background")]
    public Texture2D BackgroundTexture;
    [Tooltip("Use the two colors below instead of the assigned background texture.")]
    public bool UseBackgroundColors;
    public Color BackgroundTop;
    public Color BackgroundBottom;

    [Header("Mist and descending rim")]
    public Color MistTint;
    public Texture2D RimFadeTexture;

    [HideInInspector] public Material BackgroundMaterial;
    [HideInInspector] public Material MistMaterial;
    [HideInInspector] public Material RimMaterial;
    [SerializeField, HideInInspector] private List<MaterialBinding> _materialBindings = new List<MaterialBinding>();

    public IReadOnlyList<MaterialBinding> MaterialBindings => _materialBindings;

    public void BindMaterial(Material material, Role role)
    {
        if (!material) throw new ArgumentNullException(nameof(material));

        var binding = new MaterialBinding { Material = material, Role = role };
        for (int i = 0; i < _materialBindings.Count; i++)
        {
            if (_materialBindings[i].Material != material) continue;
            _materialBindings[i] = binding;
            return;
        }
        _materialBindings.Add(binding);
    }

    internal Color ColorFor(Role role) => role switch
    {
        Role.Floor => Floor,
        Role.FloorEdge => FloorEdge,
        Role.WallCap => WallCap,
        Role.WallBody => WallBody,
        Role.ReflectorBody => ReflectorBody,
        Role.ReflectorTrack => ReflectorTrack,
        Role.ReflectorGuide => ReflectorGuide,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };
}
