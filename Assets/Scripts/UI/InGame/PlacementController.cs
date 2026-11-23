// 역할: 탭·드래그 입력을 배치·선택·이동·회전·제거 명령으로 바꿔 실행한다.
// 의존: InGameInputRouter(구독), CameraController(좌표 변환), InGameManager, IPlacementCommand·Place·Remove·Move·Rotate·SetDirectionCommand, MapRoot·MapGrid·PlaceableTile·IRotatable(Objects)
// 비고: 편집 상태에서만 동작한다. 스폰 칸 탭은 출발 방향 회전으로 고정되며, 스폰 칸 배치 금지는 MapGrid.CanPlace가 판정한다.
//       목록에서 고른 오브젝트(SelectedTile)와 맵에서 고른 배치 오브젝트(SelectedCell)는 동시에 선택되지 않는다.
//       맵 선택 중 탭: 선택된 칸 = 해제, 다른 배치 오브젝트 = 선택 변경, 놓을 수 있는 칸 = 이동 후 해제, 놓을 수 없는 칸 = 해제.
//       놓은 오브젝트 위에서 시작한 드래그는 (선택하지 않았어도 고른 뒤) 이동이고, 놓으면 선택을 푼다.
//       그 밖의 맵 드래그는 카메라 이동이라 선택을 유지한다.
//       삭제는 DeleteSelected(삭제 아이콘) 또는 놓은 오브젝트 더블탭(_doubleTapSeconds 안에 같은 칸 두 번)으로 한다.
//       회전은 RotateSelected(회전 아이콘)로 하고 선택을 유지한다.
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
        // 놓은 오브젝트를 이 시간 안에 두 번 탭하면 걷는다 (초)
        [SerializeField] private float _doubleTapSeconds = 0.3f;

        private MapRoot _map;
        private PlaceableTile _selectedTile;
        private PlaceableTile _draggingTile;
        private Vector3Int? _selectedCell;
        private bool _isMovingSelection;
        private bool _isEditable;
        // 더블탭 판정: 마지막으로 탭한 놓은 오브젝트의 칸과 시각
        private Vector3Int? _lastPlacedTapCell;
        private float _lastPlacedTapTime;

        // 목록에서 고른 오브젝트가 바뀜 (null = 해제)
        public event Action<PlaceableTile> SelectionChanged;
        // 맵에서 고른 배치 오브젝트의 칸이 바뀜 (null = 해제)
        public event Action<Vector3Int?> PlacedSelectionChanged;

        public PlaceableTile SelectedTile => _selectedTile;
        public Vector3Int? SelectedCell => _selectedCell;
        // 선택된 오브젝트를 끌어서 옮기는 중인지
        public bool IsMovingSelection => _isMovingSelection;

        // 배치 모드: 편집 중이고 목록 오브젝트를 골랐거나 끌고 있거나, 맵의 놓은 오브젝트를 골랐거나 옮기는 중 (명세 3.6, 그리드 표시 조건)
        // 놓은 오브젝트를 고른 상태도 처음 배치할 때처럼 그리드와 미리보기가 커서를 따라온다 (사용자 결정)
        public bool IsPlacing => _isEditable && _map != null
            && (_selectedTile != null || _draggingTile != null || _selectedCell.HasValue || _isMovingSelection);

        // 미리보기로 보여 줄 오브젝트: 목록에서 끄는 것 > 맵에서 고른 것 > 목록에서 고른 것
        public PlaceableTile PreviewTile
        {
            get
            {
                if (_draggingTile != null) return _draggingTile;
                if (_selectedCell.HasValue && _map != null) return _map.MapGrid.GetTile(_selectedCell.Value) as PlaceableTile;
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
            // 끌어서 옮기는 중이면 원래 칸에 다시 놓는 것도 허용한다
            canPlace = _map.MapGrid.CanPlace(cell) || (_isMovingSelection && cell == _selectedCell);
            return true;
        }

        // 선택된 칸의 왼쪽 변 가운데를 화면 좌표로 구한다 (삭제 아이콘 위치)
        public bool TryGetSelectionAnchor(out Vector2 leftScreen)
        {
            leftScreen = default;
            if (!_isEditable || _map == null || !_selectedCell.HasValue) return false;

            MapGrid grid = _map.MapGrid;
            Vector3Int cell = _selectedCell.Value;
            Vector3 bottomLeft = grid.CellToWorld(cell);
            Vector3 topLeft = grid.CellToWorld(cell + Vector3Int.up);
            leftScreen = _cameraController.WorldToScreen((bottomLeft + topLeft) * 0.5f);
            return true;
        }

        // 편집 중이고 맵에서 고른 오브젝트를 회전할 수 있는지 (회전 아이콘 표시 조건)
        public bool CanRotateSelected => _isEditable && _map != null && _selectedCell.HasValue
            && _map.GetObjectAt(_selectedCell.Value) is IRotatable rotatable && rotatable.CanRotate;

        // 선택된 칸의 위쪽 변 가운데를 화면 좌표로 구한다 (회전 아이콘 위치)
        public bool TryGetSelectionTopAnchor(out Vector2 topScreen)
        {
            topScreen = default;
            if (!_isEditable || _map == null || !_selectedCell.HasValue) return false;

            MapGrid grid = _map.MapGrid;
            Vector3Int cell = _selectedCell.Value;
            Vector3 topLeft = grid.CellToWorld(cell + Vector3Int.up);
            Vector3 topRight = grid.CellToWorld(cell + new Vector3Int(1, 1, 0));
            topScreen = _cameraController.WorldToScreen((topLeft + topRight) * 0.5f);
            return true;
        }

        // 맵에서 고른 오브젝트를 한 단계 회전한다 (선택은 그대로 둔다)
        public bool RotateSelected()
        {
            if (!_selectedCell.HasValue) return false;
            return Execute(new RotateCommand(_selectedCell.Value));
        }

        // 입력 이벤트 구독
        private void OnEnable()
        {
            _inputRouter.MapTapped += HandleMapTapped;
            _inputRouter.ObjectDragStarted += HandleObjectDragStarted;
            _inputRouter.ObjectDragEnded += HandleObjectDragEnded;
            _inputRouter.ObjectDragCanceled += HandleObjectDragCanceled;
            _inputRouter.ListDragEnded += HandleListDragEnded;
            _inputRouter.ListDragCanceled += HandleListDragCanceled;
            _inputRouter.SetObjectDragHitTest(IsOverPlacedObject);
        }

        // 입력 이벤트 구독 해제
        private void OnDisable()
        {
            _inputRouter.MapTapped -= HandleMapTapped;
            _inputRouter.ObjectDragStarted -= HandleObjectDragStarted;
            _inputRouter.ObjectDragEnded -= HandleObjectDragEnded;
            _inputRouter.ObjectDragCanceled -= HandleObjectDragCanceled;
            _inputRouter.ListDragEnded -= HandleListDragEnded;
            _inputRouter.ListDragCanceled -= HandleListDragCanceled;
            _inputRouter.SetObjectDragHitTest(null);
        }

        // 배치 대상 맵을 바꾸고 진행 중인 선택·드래그를 비운다
        public void SetMap(MapRoot map)
        {
            _map = map;
            ClearInteraction();
        }

        // 편집 가능 여부를 바꾼다 (편집이 끝나면 맵 선택도 푼다)
        public void SetEditable(bool editable)
        {
            _isEditable = editable;
            if (!editable)
            {
                _draggingTile = null;
                ClearPlacedSelection();
            }
        }

        // 탭-탭 배치용으로 오브젝트를 선택한다 (같은 것을 다시 고르면 해제, 고르면 맵 선택은 푼다)
        public void Select(PlaceableTile tile)
        {
            _selectedTile = _selectedTile == tile ? null : tile;
            if (_selectedTile != null) ClearPlacedSelection();
            SelectionChanged?.Invoke(_selectedTile);
        }

        // 맵에서 고른 배치 오브젝트 선택을 푼다
        public void ClearPlacedSelection()
        {
            _isMovingSelection = false;
            SetPlacedSelection(null);
        }

        // 선택된 배치 오브젝트를 걷고 선택을 푼다 (삭제 아이콘)
        public bool DeleteSelected()
        {
            if (!_selectedCell.HasValue) return false;

            bool removed = Execute(new RemoveCommand(_selectedCell.Value));
            ClearPlacedSelection();
            return removed;
        }

        // 리스트에서 시작된 드래그 대상을 정한다 (맵 선택은 푼다)
        public void BeginListDrag(PlaceableTile tile)
        {
            if (!_isEditable) return;

            _draggingTile = tile;
            ClearPlacedSelection();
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
            if (!_isEditable || _map == null) return;

            ClearPlacedSelection();
            _map.RemoveAllPlaced();
        }

        // 맵 탭: 스폰 칸이면 방향 회전, 맵 선택 중이면 해제·변경·이동, 플레이어가 놓은 칸이면 선택, 목록 오브젝트를 골랐으면 배치
        private void HandleMapTapped(Vector2 screenPosition)
        {
            if (!_isEditable || _map == null) return;

            Vector3Int cell = ScreenToCell(screenPosition);

            // 놓은 오브젝트를 빠르게 두 번 탭하면 걷어서 목록으로 돌려보낸다
            if (IsDoubleTap(cell))
            {
                Execute(new RemoveCommand(cell));
                ClearPlacedSelection();
                return;
            }

            if (_map.MapGrid.IsSpawnCell(cell))
            {
                ClearPlacedSelection();
                Execute(new SetDirectionCommand(_inGameManager));
                return;
            }

            if (_selectedCell.HasValue)
            {
                HandleTapWhileSelected(cell);
                return;
            }

            if (_map.IsPlacedByPlayer(cell))
            {
                SelectPlaced(cell);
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

        // 맵 선택 중 탭: 선택된 칸 = 해제, 다른 배치 오브젝트 = 선택 변경, 놓을 수 있는 칸 = 이동, 놓을 수 없는 칸 = 해제
        private void HandleTapWhileSelected(Vector3Int cell)
        {
            if (cell == _selectedCell.Value) ClearPlacedSelection();
            else if (_map.IsPlacedByPlayer(cell)) SelectPlaced(cell);
            else if (_map.MapGrid.CanPlace(cell)) MoveSelection(cell);
            else ClearPlacedSelection();
        }

        // 맵의 배치 오브젝트를 고른다 (목록 선택은 푼다)
        private void SelectPlaced(Vector3Int cell)
        {
            if (_selectedTile != null) Select(_selectedTile);
            SetPlacedSelection(cell);
        }

        // 선택된 오브젝트를 옮기고, 옮겨졌으면 선택을 푼다 (탭 이동, 드래그 이동 모두. 옮기지 못하면 선택 유지)
        private void MoveSelection(Vector3Int toCell)
        {
            Vector3Int fromCell = _selectedCell.Value;
            if (toCell == fromCell) return;
            if (Execute(new MoveCommand(fromCell, toCell))) ClearPlacedSelection();
        }

        // 같은 놓은 오브젝트를 짧은 간격으로 두 번 탭했는지 확인한다 (첫 탭이 이미 놓인 오브젝트였을 때만)
        private bool IsDoubleTap(Vector3Int cell)
        {
            bool isDouble = _lastPlacedTapCell == cell && Time.unscaledTime - _lastPlacedTapTime <= _doubleTapSeconds;
            _lastPlacedTapCell = isDouble ? null : (_map.IsPlacedByPlayer(cell) ? cell : (Vector3Int?)null);
            _lastPlacedTapTime = Time.unscaledTime;
            return isDouble && _map.IsPlacedByPlayer(cell);
        }

        // 맵 선택 칸을 바꾸고 알린다
        private void SetPlacedSelection(Vector3Int? cell)
        {
            if (_selectedCell == cell) return;

            _selectedCell = cell;
            PlacedSelectionChanged?.Invoke(cell);
        }

        // 입력 라우터의 오브젝트 드래그 판정: 편집 중 플레이어가 놓은 칸 위에서 누른 경우 (선택하지 않았어도)
        private bool IsOverPlacedObject(Vector2 screenPosition)
        {
            return _isEditable && _map != null && _map.IsPlacedByPlayer(ScreenToCell(screenPosition));
        }

        // 놓은 오브젝트 드래그 시작: 선택되지 않은 오브젝트면 먼저 고른 뒤 옮긴다
        private void HandleObjectDragStarted(Vector2 screenPosition)
        {
            _isMovingSelection = false;
            if (!IsOverPlacedObject(screenPosition)) return;

            Vector3Int cell = ScreenToCell(screenPosition);
            if (_selectedCell != cell) SelectPlaced(cell);
            _isMovingSelection = true;
        }

        // 선택된 오브젝트 드래그 종료: 놓은 칸으로 이동 (놓을 수 없는 칸이면 그대로)
        private void HandleObjectDragEnded(Vector2 screenPosition)
        {
            if (!_isMovingSelection) return;

            _isMovingSelection = false;
            if (_selectedCell.HasValue) MoveSelection(ScreenToCell(screenPosition));
        }

        // 선택된 오브젝트 드래그를 UI 위에서 놓았거나 입력이 꺼짐: 옮기지 않고 끝낸다
        private void HandleObjectDragCanceled()
        {
            _isMovingSelection = false;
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

        // 화면 좌표를 맵 칸 좌표로 바꾼다
        private Vector3Int ScreenToCell(Vector2 screenPosition)
        {
            return _map.MapGrid.WorldToCell(_cameraController.ScreenToWorld(screenPosition));
        }

        // 선택·드래그를 모두 비운다
        private void ClearInteraction()
        {
            _draggingTile = null;
            ClearPlacedSelection();
            if (_selectedTile != null) Select(_selectedTile);
        }
    }
}
