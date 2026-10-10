// 역할: 칸 좌표와 월드 좌표를 변환하고 배치 가능한 칸인지 판정한다.
// 의존: Grid, Tilemap
// MapRoot가 생성해 보유하는 순수 클래스. 맵 범위는 MapRoot가 인스펙터 값으로 넘긴다.

using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 맵 좌표 변환과 배치 가능 판정
    public class MapGrid
    {
        private readonly Grid _grid;
        private readonly Tilemap _objectTilemap;
        private readonly BoundsInt _cellBounds;

        // 맵의 Grid, 오브젝트 Tilemap, 칸 범위를 받아 만든다
        public MapGrid(Grid grid, Tilemap objectTilemap, BoundsInt cellBounds)
        {
            _grid = grid;
            _objectTilemap = objectTilemap;
            _cellBounds = cellBounds;
        }

        public BoundsInt CellBounds => _cellBounds;

        // 칸 좌표를 칸 중앙의 월드 좌표로 바꾼다
        public Vector3 CellToWorldCenter(Vector3Int cell)
        {
            return _grid.GetCellCenterWorld(cell);
        }

        // 월드 좌표를 칸 좌표로 바꾼다
        public Vector3Int WorldToCell(Vector3 worldPosition)
        {
            return _grid.WorldToCell(worldPosition);
        }

        // 칸이 맵 범위 안인지 반환한다
        public bool IsInside(Vector3Int cell)
        {
            return _cellBounds.Contains(cell);
        }

        // 칸이 맵 안이고 비어 있어 배치할 수 있는지 반환한다
        public bool CanPlace(Vector3Int cell)
        {
            return IsInside(cell) && !_objectTilemap.HasTile(cell);
        }
    }
}
