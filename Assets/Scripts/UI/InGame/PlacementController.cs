// 역할: 탭·드래그·길게 누름 입력을 배치·제거·위치 변경 명령으로 바꿔 실행한다.
// 의존: InGameInputRouter(구독), CameraController(좌표 변환), IPlacementCommand·PlaceCommand·RemoveCommand·MoveCommand, MapRoot·PlaceableTile(Objects)
// 비고: 편집 상태에서만 동작하며, 제거·이동 가능 여부는 MapRoot가 플레이어 배치 칸인지로 판정한다. 실행 취소 이력은 두지 않는다.
using System;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 배치 입력 처리와 명령 실행
    public class PlacementController : MonoBehaviour
    {
        [SerializeField] private InGameInputRouter _inputRouter;
        [SerializeField] private CameraController _cameraController;

        private MapRoot _map;
        private PlaceableTile _selectedTile;
        private PlaceableTile _draggingTile;
        private Vector3Int? _movingFromCell;
        private bool _isEditable;

        public event Action<PlaceableTile> SelectionChanged;

        public PlaceableTile SelectedTile => _selectedTile;

        // 입력 이벤트 구독
        private void OnEnable()
        {
            _inputRouter.MapTapped += HandleMapTapped;
            _inputRouter.MapLongPressed += HandleMapLongPressed;
            _inputRouter.MapLongPressDragEnded += HandleMapLongPressDragEnded;
            _inputRouter.ListDragEnded += HandleListDragEnded;
        }

        // 입력 이벤트 구독 해제
        private void OnDisable()
        {
            _inputRouter.MapTapped -= HandleMapTapped;
            _inputRouter.MapLongPressed -= HandleMapLongPressed;
            _inputRouter.MapLongPressDragEnded -= HandleMapLongPressDragEnded;
            _inputRouter.ListDragEnded -= HandleListDragEnded;
        }

        // 배치 대상 맵을 바꾸고 진행 중인 선택·드래그를 비운다
        public void SetMap(MapRoot map)
        {
            _map = map;
            ClearInteraction();
        }

        // 편집 가능 여부를 바꾼다
        public void SetEditable(bool editable)
        {
            _isEditable = editable;
            if (!editable)
            {
                _draggingTile = null;
                _movingFromCell = null;
            }
        }

        // 탭-탭 배치용으로 오브젝트를 선택한다 (같은 것을 다시 고르면 해제)
        public void Select(PlaceableTile tile)
        {
            _selectedTile = _selectedTile == tile ? null : tile;
            SelectionChanged?.Invoke(_selectedTile);
        }

        // 리스트에서 시작된 드래그 대상을 정한다
        public void BeginListDrag(PlaceableTile tile)
        {
            if (_isEditable) _draggingTile = tile;
        }

        // 명령을 맵에 실행한다
        public bool Execute(IPlacementCommand command)
        {
            if (!_isEditable || _map == null || command == null) return false;
            return command.Execute(_map);
        }

        // 배치한 오브젝트를 모두 제거한다
        public void ResetAll()
        {
            if (_isEditable && _map != null) _map.RemoveAllPlaced();
        }

        // 맵 탭: 플레이어가 놓은 칸이면 제거, 오브젝트를 선택 중이면 배치
        private void HandleMapTapped(Vector2 screenPosition)
        {
            if (!_isEditable || _map == null) return;

            Vector3Int cell = ScreenToCell(screenPosition);
            if (_map.IsPlacedByPlayer(cell))
            {
                Execute(new RemoveCommand(cell));
                return;
            }

            if (_selectedTile == null) return;

            // 마지막 하나를 놓았으면 선택을 풀어 빈 수량으로 다시 배치하려는 탭을 막는다
            if (Execute(new PlaceCommand(_selectedTile, cell)) && _map.Inventory.GetRemaining(_selectedTile) <= 0)
            {
                Select(_selectedTile);
            }
        }

        // 맵 길게 누름: 플레이어가 놓은 오브젝트면 위치 변경 시작
        private void HandleMapLongPressed(Vector2 screenPosition)
        {
            _movingFromCell = null;
            if (!_isEditable || _map == null) return;

            Vector3Int cell = ScreenToCell(screenPosition);
            if (_map.IsPlacedByPlayer(cell)) _movingFromCell = cell;
        }

        // 위치 변경 드래그 종료: 놓은 칸으로 이동
        private void HandleMapLongPressDragEnded(Vector2 screenPosition)
        {
            if (!_movingFromCell.HasValue) return;

            Execute(new MoveCommand(_movingFromCell.Value, ScreenToCell(screenPosition)));
            _movingFromCell = null;
        }

        // 리스트 드래그 종료: 놓은 칸에 배치
        private void HandleListDragEnded(Vector2 screenPosition)
        {
            if (_draggingTile == null) return;

            Execute(new PlaceCommand(_draggingTile, ScreenToCell(screenPosition)));
            _draggingTile = null;
        }

        // 화면 좌표를 맵 칸 좌표로 바꾼다
        private Vector3Int ScreenToCell(Vector2 screenPosition)
        {
            return _map.MapGrid.WorldToCell(_cameraController.ScreenToWorld(screenPosition));
        }

        // 선택·드래그·이동 대기를 모두 비운다
        private void ClearInteraction()
        {
            _draggingTile = null;
            _movingFromCell = null;
            if (_selectedTile != null) Select(_selectedTile);
        }
    }
}