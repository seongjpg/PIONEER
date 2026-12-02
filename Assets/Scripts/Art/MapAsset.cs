using System;
using UnityEngine;

namespace Pioneer.Objects
{
    [DisallowMultipleComponent]
    public sealed class MapAsset : MonoBehaviour
    {
        [Serializable]
        internal struct VisualBinding
        {
            public ObjectTile Tile;
            public Transform Model;
            public string ModelPart;
            public string ModelOnPart;
            public Vector3 ModelOnPartOffset;
            public string ModelParentPath;
            public string OmittedModelPrefix;
            public Vector3 ModelOffset;
            public Vector3 ModelEulerOffset;
            public MaterialOverride ModelMaterial;
            public Sprite Sprite;
            // For model bindings this renderer remains visible as an overlay.
            public string SpriteRendererPath;
            public float SpriteZ;
            public Transform SpawnedModel;
        }

        [Serializable]
        internal struct MaterialOverride
        {
            public string RendererPath;
            public int Slot;
            public Material Material;
        }

        [SerializeField] private VisualBinding[] _visuals = Array.Empty<VisualBinding>();

        [SerializeField] private Transform _reverseBallModel;
        [SerializeField] private ObjectTile _triggerStarTile;
        internal Transform ReverseBallModel => _reverseBallModel;
        internal ObjectTile TriggerStarTile => _triggerStarTile;

        internal bool TryGetVisual(ObjectTile tile, out VisualBinding visual)
        {
            return TryFindVisual(tile, out visual) ||
                   (tile && tile.VisualSource && TryFindVisual(tile.VisualSource, out visual));
        }

        private bool TryFindVisual(ObjectTile tile, out VisualBinding visual)
        {
            foreach (var binding in _visuals)
            {
                if (binding.Tile != tile || (!binding.Model && !binding.Sprite)) continue;
                visual = binding;
                return true;
            }

            visual = default;
            return false;
        }
    }
}
