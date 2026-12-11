// 역할: 칸 좌표와 월드 좌표를 변환하고 배치 가능한 칸인지 판정한다.
// 의존: Grid, Tilemap
// MapRoot가 생성해 보유하는 순수 클래스. 맵 범위는 MapRoot가, 스폰 칸은 MapLoader로부터 받으며, 이후 스폰 칸 정보는 이 클래스만 가진다.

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
        private readonly Tilemap _placementArea;
        private Vector3Int _spawnCell;
        private bool _hasSpawnCell;

        // 맵의 Grid, 오브젝트 Tilemap, 칸 범위를 받아 만든다
        public MapGrid(Grid grid, Tilemap objectTilemap, BoundsInt cellBounds, Tilemap placementArea = null)
        {
            _grid = grid;
            _objectTilemap = objectTilemap;
            _cellBounds = cellBounds;
            _placementArea = placementArea;
        }

        public BoundsInt CellBounds => _cellBounds;
        public Vector3Int SpawnCell => _spawnCell;

        // 공의 스폰 칸을 정한다 (이 칸은 배치 불가, 탭하면 방향 회전)
        public void SetSpawnCell(Vector3Int cell)
        {
            _spawnCell = cell;
            _hasSpawnCell = true;
        }

        // 칸이 공의 스폰 칸인지 반환한다
        public bool IsSpawnCell(Vector3Int cell)
        {
            return _hasSpawnCell && cell == _spawnCell;
        }

        // 칸 좌표를 칸 중앙의 월드 좌표로 바꾼다
        public Vector3 CellToWorldCenter(Vector3Int cell)
        {
            return _grid.GetCellCenterWorld(cell);
        }

        // 칸 좌표를 칸 모서리(왼쪽 아래)의 월드 좌표로 바꾼다
        public Vector3 CellToWorld(Vector3Int cell)
        {
            return _grid.CellToWorld(cell);
        }

        // 칸에 놓인 오브젝트 타일을 반환한다 (없으면 null)
        public TileBase GetTile(Vector3Int cell)
        {
            return _objectTilemap.GetTile(cell);
        }

        // 월드 좌표를 칸 좌표로 바꾼다
        public Vector3Int WorldToCell(Vector3 worldPosition)
        {
            return _grid.WorldToCell(worldPosition);
        }

        // 칸 범위가 차지하는 월드 영역을 반환한다 (카메라 위치·줌 제한 기준)
        public Bounds GetWorldBounds()
        {
            Vector3 min = _grid.CellToWorld(_cellBounds.min);
            Vector3 max = _grid.CellToWorld(_cellBounds.max);
            Bounds bounds = new Bounds();
            bounds.SetMinMax(Vector3.Min(min, max), Vector3.Max(min, max));
            return bounds;
        }

        // 칸이 맵 범위 안인지 반환한다
        public bool IsInside(Vector3Int cell)
        {
            return _cellBounds.Contains(cell);
        }

        // 배치 금지 표시는 오브젝트가 없더라도 타일 자체가 칸을 점유한다.
        public bool IsPlacementBlocked(Vector3Int cell)
        {
            return _objectTilemap.GetTile(cell) is PlacementBlockedTile;
        }

        // 플레이어 배치 전용 판정. 공·빔·바람·이동 블록의 이동 판정에는 사용하지 않는다.
        public bool IsInPlacementArea(Vector3Int cell)
        {
            return IsInside(cell) && (_placementArea == null || _placementArea.HasTile(cell));
        }

        public bool CanPlace(Vector3Int cell)
        {
            return IsInPlacementArea(cell) && !IsSpawnCell(cell) && !_objectTilemap.HasTile(cell);
        }
    }
}