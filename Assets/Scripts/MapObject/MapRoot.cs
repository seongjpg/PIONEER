// 역할: 맵 프리팹의 루트로서 GridObject를 등록하고, 배치 반영과 런 상태 저장·복원을 맡는다.
// 의존: MapGrid, PlacementInventory, GridObject, PlaceableTile, Grid·Tilemap
// MapLoader가 Instantiate하며, 배치 명령은 이 클래스를 통해서만 맵을 바꾼다. 플레이어가 회전시킨 배치 칸의 회전 상태도 칸별로 둔다.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 맵 루트: 오브젝트 등록·배치 반영·런 상태 관리
    [RequireComponent(typeof(MapStarGoal))]
    public class MapRoot : MonoBehaviour
    {
        [SerializeField] private Grid _grid;
        [SerializeField] private Tilemap _objectTilemap;
        [SerializeField] private PlacementInventory _inventory;
        [SerializeField] private BoundsInt _cellBounds;
        [Tooltip("Optional tilemap defining the placement area. Leave empty to use Cell Bounds.")]
        [SerializeField] private Tilemap _placementArea;

        private MapGrid _mapGrid;
        private readonly List<GridObject> _objects = new List<GridObject>();
        private readonly HashSet<Vector3Int> _playerPlacedCells = new HashSet<Vector3Int>();
        // 플레이어가 회전시킨 배치 칸의 회전 상태 (이동하면 오브젝트가 다시 만들어지므로 칸별로 따로 둔다)
        private readonly Dictionary<Vector3Int, int> _placedRotation = new Dictionary<Vector3Int, int>();

        // 타일 오브젝트가 MapRoot.Awake보다 먼저 초기화될 수 있어 처음 접근할 때 만든다
        public MapGrid MapGrid
        {
            get
            {
                if (_mapGrid == null) _mapGrid = new MapGrid(_grid, _objectTilemap, _cellBounds, _placementArea);
                return _mapGrid;
            }
        }
        public PlacementInventory Inventory => _inventory;
        public int RequiredStarCount => TryGetComponent<MapStarGoal>(out var goal)
            ? goal.RequiredStarCount : Pioneer.Ball.BallModel.DefaultRequiredStarCount;

        // MapGrid 생성과 참조 캐싱, 실행 중에는 프리팹이 그리므로 오브젝트 타일맵 스프라이트를 끈다
        private void Awake()
        {
            _ = MapGrid;
            if (_objectTilemap != null && _objectTilemap.TryGetComponent(out TilemapRenderer tilemapRenderer))
                tilemapRenderer.enabled = false;
        }

        // 오브젝트를 등록한다
        public void Register(GridObject gridObject)
        {
            if (!_objects.Contains(gridObject)) _objects.Add(gridObject);
        }

        // 오브젝트 등록을 해제한다
        public void Unregister(GridObject gridObject)
        {
            _objects.Remove(gridObject);
        }

        // 해당 칸에 배치 오브젝트를 놓는다
        public bool TryPlace(PlaceableTile tile, Vector3Int cell)
        {
            if (tile == null) return false;
            if (!MapGrid.CanPlace(cell)) return false;
            if (!_inventory.TryConsume(tile)) return false;

            // SetTile 안에서 ObjectTile.StartUp이 IsPlacedByPlayer를 묻기 때문에 먼저 기록한다
            _playerPlacedCells.Add(cell);
            _objectTilemap.SetTile(cell, tile);
            return true;
        }

        // 해당 칸의 배치 오브젝트를 제거한다
        public bool TryRemove(Vector3Int cell, out PlaceableTile removedTile)
        {
            removedTile = null;
            if (!_playerPlacedCells.Contains(cell)) return false;

            removedTile = _objectTilemap.GetTile<PlaceableTile>(cell);
            ClearPlayerCell(cell);
            if (removedTile != null) _inventory.Refund(removedTile);
            return true;
        }

        // 배치 오브젝트를 다른 칸으로 옮긴다
        public bool TryMove(Vector3Int fromCell, Vector3Int toCell)
        {
            if (!_playerPlacedCells.Contains(fromCell) || !MapGrid.CanPlace(toCell)) return false;

            PlaceableTile tile = _objectTilemap.GetTile<PlaceableTile>(fromCell);
            if (tile == null) return false;

            // 회전 상태는 새 칸으로 옮긴다 (SetTile 안의 StartUp이 ApplyStoredRotation으로 적용한다)
            bool rotated = _placedRotation.TryGetValue(fromCell, out int rotation);
            ClearPlayerCell(fromCell);
            _playerPlacedCells.Add(toCell);
            if (rotated) _placedRotation[toCell] = rotation;
            _objectTilemap.SetTile(toCell, tile);
            return true;
        }

        // 플레이어가 놓은 칸의 오브젝트를 한 단계 회전하고 상태를 저장한다
        public bool TryRotate(Vector3Int cell)
        {
            if (!TryGetPlacedRotatable(cell, out IRotatable rotatable) || !rotatable.CanRotate) return false;

            rotatable.Rotate();
            _placedRotation[cell] = rotatable.RotationState;
            return true;
        }

        // 플레이어가 놓은 칸의 회전 상태를 정한다 (회전 되돌리기용)
        public bool TrySetRotation(Vector3Int cell, int state)
        {
            if (!TryGetPlacedRotatable(cell, out IRotatable rotatable)) return false;

            rotatable.ApplyRotationState(state);
            _placedRotation[cell] = rotatable.RotationState;
            return true;
        }

        // 플레이어가 놓은 칸의 회전 상태를 읽는다 (회전할 수 없는 오브젝트면 false)
        public bool TryGetRotation(Vector3Int cell, out int state)
        {
            state = 0;
            if (!TryGetPlacedRotatable(cell, out IRotatable rotatable)) return false;

            state = rotatable.RotationState;
            return true;
        }

        // 새로 만들어진 오브젝트에 그 칸에 저장된 회전 상태를 적용한다 (ObjectTile.StartUp에서 부른다)
        public void ApplyStoredRotation(GridObject gridObject)
        {
            if (gridObject is IRotatable rotatable && _placedRotation.TryGetValue(gridObject.Cell, out int state))
            {
                rotatable.ApplyRotationState(state);
            }
        }

        // 플레이어가 놓은 칸의 회전 가능한 오브젝트를 찾는다
        private bool TryGetPlacedRotatable(Vector3Int cell, out IRotatable rotatable)
        {
            rotatable = null;
            if (!_playerPlacedCells.Contains(cell)) return false;

            rotatable = GetObjectAt(cell) as IRotatable;
            return rotatable != null;
        }

        // 해당 칸에 놓인 오브젝트가 플레이어 배치인지 반환한다
        public bool IsPlacedByPlayer(Vector3Int cell)
        {
            return _playerPlacedCells.Contains(cell);
        }

        // 플레이어가 배치한 오브젝트를 모두 제거한다
        public void RemoveAllPlaced()
        {
            foreach (Vector3Int cell in new List<Vector3Int>(_playerPlacedCells))
            {
                ClearPlayerCell(cell);
            }
            _inventory.ResetAll();
        }

        // 런 시작 전 모든 오브젝트 상태를 저장한다
        public void SaveRunState()
        {
            for (int i = 0; i < _objects.Count; i++) _objects[i].SaveRunState();
        }

        // 런 종료 후 모든 오브젝트 상태를 복원한다
        public void RestoreRunState()
        {
            for (int i = 0; i < _objects.Count; i++) _objects[i].RestoreRunState();
        }

        // 신호를 맵의 다른 오브젝트들에 전달한다
        public void BroadcastSignal(GridObject sender)
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != sender) _objects[i].ReceiveSignal(sender);
            }
        }

        // 카메라 맞춤용 맵 영역을 반환한다
        public Bounds GetWorldBounds()
        {
            Vector3 min = _grid.CellToWorld(_cellBounds.min);
            Vector3 max = _grid.CellToWorld(_cellBounds.max);
            Bounds bounds = new Bounds();
            bounds.SetMinMax(Vector3.Min(min, max), Vector3.Max(min, max));
            return bounds;
        }

        // 플레이어 배치 칸을 비운다 (타일을 지우면 생성된 오브젝트도 함께 파괴된다)
        private void ClearPlayerCell(Vector3Int cell)
        {
            _playerPlacedCells.Remove(cell);
            _placedRotation.Remove(cell);
            _objectTilemap.SetTile(cell, null);
        }

        // 해당 칸의 오브젝트를 반환한다 (없으면 null)
        public GridObject GetObjectAt(Vector3Int cell)
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i].Cell == cell) return _objects[i];
            }

            return null;
        }
    }
}