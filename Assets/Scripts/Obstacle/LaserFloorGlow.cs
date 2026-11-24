using UnityEngine;

namespace Pioneer.Objects
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class LaserFloorGlow : MonoBehaviour
    {
        [SerializeField] private ObjectTile _borderTile;

        private void OnEnable()
        {
            var glow = GetComponent<SpriteRenderer>();
            var beam = GetComponentInParent<LaserBeam>();
            var map = GetComponentInParent<MapRoot>();
            if (!beam || !map || !_borderTile)
            {
                glow.enabled = false;
                return;
            }

            MapGrid grid = map.MapGrid;
            Vector3Int cell = grid.WorldToCell(beam.transform.position);
            glow.enabled = grid.IsInside(cell) && grid.GetTile(cell) != _borderTile;
        }
    }
}
