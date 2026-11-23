// 역할: 탭·드래그·길게 누름 입력을 배치·제거·위치 변경 명령으로 바꿔 실행한다.
// 의존: InGameInputRouter(구독), CameraController(좌표 변환), InGameManager, IPlacementCommand·Place·Remove·Move·SetDirectionCommand, MapRoot·PlaceableTile(Objects)
// 비고: 편집 상태에서만 동작한다. 스폰 칸 탭은 출발 방향 회전으로 고정되며, 스폰 칸 배치 금지는 MapGrid.CanPlace가 판정한다.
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
        [SerializeField] private InGameManager _inGameManager;

        private MapRoot _map;
        private PlaceableTile _selectedTile;
        private PlaceableTile _draggingTile;
        private Vector3Int? _movingFromCell;
        private bool _isEditable;

        public event Action<PlaceableTile> SelectionChanged;

        public PlaceableTile SelectedTile => _selectedTile;

        // 배치 모드: 편집 중이고 오브젝트를 골랐거나 끌고 있거나 옮기는 중 (명세 3.6, 그리드 표시 조건)
        public bool IsPlacing => _isEditable && _map != null
            && (_selectedTile != null || _draggingTile != null || _movingFromCell.HasValue);

        // 미리보기로 보여 줄 오브젝트: 끄는 것 > 옮기는 것 > 고른 것
        public PlaceableTile PreviewTile
        {
            get
            {
                if (_draggingTile != null) return _draggingTile;
                if (_movingFromCell.HasValue && _map != null) return _map.MapGrid.GetTile(_movingFromCell.Value) as PlaceableTile;
                return _selectedTile;
            }
        }

        // 화면 좌표 아래의 맵 위치와 칸, 그 칸에 미리보기 오브젝트를 놓을 수 있는지 구한다
        public bool TryGetPreviewTarget(Vector2 screenPosition, out Vector3 world, out Vector3Int cell, out bool canPlace)
        {
            world = default;
            cell = default;
            canPlace = false;
            if (_map == null) return false;

            world = _cameraController.ScreenToWorld(screenPosition);
            cell = _map.MapGrid.WorldToCell(world);
            // 옮기는 중이면 원래 칸에 다시 놓는 것도 허용한다
            canPlace = _map.MapGrid.CanPlace(cell) || (_movingFromCell.HasValue && cell == _movingFromCell.Value);
            return true;
        }

        // 입력 이벤트 구독
        private void OnEnable()
        {
            _inputRouter.MapTapped += HandleMapTapped;
            _inputRouter.MapLongPressed += HandleMapLongPressed;
            _inputRouter.MapLongPressDragEnded += HandleMapLongPressDragEnded;
            _inputRouter.ListDragEnded += HandleListDragEnded;
            _inputRouter.ListDragCanceled += HandleListDragCanceled;
            _inputRouter.MapLongPressDragCanceled += HandleMapLongPressDragCanceled;
        }

        // 입력 이벤트 구독 해제
        private void OnDisable()
        {
            _inputRouter.MapTapped -= HandleMapTapped;
            _inputRouter.MapLongPressed -= HandleMapLongPressed;
            _inputRouter.MapLongPressDragEnded -= HandleMapLongPressDragEnded;
            _inputRouter.ListDragEnded -= HandleListDragEnded;
            _inputRouter.ListDragCanceled -= HandleListDragCanceled;
            _inputRouter.MapLongPressDragCanceled -= HandleMapLongPressDragCanceled;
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

        // 맵 탭: 스폰 칸(공이 놓인 위치)이면 방향 회전, 플레이어가 놓은 칸이면 제거, 오브젝트를 선택 중이면 배치
        private void HandleMapTapped(Vector2 screenPosition)
        {
            if (!_isEditable || _map == null) return;

            Vector3Int cell = ScreenToCell(screenPosition);
            if (_map.MapGrid.IsSpawnCell(cell))
            {
                Execute(new SetDirectionCommand(_inGameManager));
                return;
            }

            if (_map.IsPlacedByPlayer(cell))
            {
                Execute(new RemoveCommand(cell));
                return;
            }

            if (_selectedTile == null) return;

            // 마지막 하나를 놓았으면 선택을 풀어 빈 수량으로 다시 배치하려는 탭을 막는다
            // (InGameUIController가 수량 0 알림에서 먼저 풀었으면 _selectedTile이 이미 null이다)
            if (Execute(new PlaceCommand(_selectedTile, cell)) && _selectedTile != null && _map.Inventory.GetRemaining(_selectedTile) <= 0)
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

        // 리스트 드래그를 UI 위에서 놓았거나 입력이 꺼짐: 놓지 않고 드래그만 끝낸다
        private void HandleListDragCanceled()
        {
            _draggingTile = null;
        }

        // 위치 변경 드래그를 UI 위에서 놓았거나 입력이 꺼짐: 옮기지 않고 끝낸다
        private void HandleMapLongPressDragCanceled()
        {
            _movingFromCell = null;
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