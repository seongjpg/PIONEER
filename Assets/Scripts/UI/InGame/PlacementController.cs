// 역할: 탭·드래그 입력을 배치·선택·이동·회전·제거 명령으로 바꿔 실행한다.
// 의존: InGameInputRouter(구독), CameraController(좌표 변환), InGameManager, IPlacementCommand·Place·Remove·Move·Rotate·SetDirectionCommand, MapRoot·MapGrid·PlaceableTile·IRotatable(Objects)
// 비고: 편집 상태에서만 동작한다. 스폰 칸 탭은 출발 방향 회전으로 고정되며, 스폰 칸 배치 금지는 MapGrid.CanPlace가 판정한다.
//       목록에서 고른 오브젝트(SelectedTile)와 맵에서 고른 배치 오브젝트(SelectedCell)는 동시에 선택되지 않는다.
//       맵 선택 중 탭: 선택된 칸 = 해제, 다른 배치 오브젝트 = 선택 변경, 놓을 수 있는 칸 = 이동 후 해제, 놓을 수 없는 칸 = 해제.
//       놓은 오브젝트 위에서 시작한 드래그는 (선택하지 않았어도 고른 뒤) 이동이고, 놓으면 선택을 푼다.
//       그 밖의 맵 드래그는 카메라 이동이라 선택을 유지한다.
//       삭제는 DeleteSelected(삭제 아이콘) 또는 놓은 오브젝트 더블탭(_doubleTapSeconds 안에 같은 칸 두 번)으로 한다.
//       회전은 RotateSelected(회전 아이콘)로 하고 선택을 유지한다.
//       이동 버튼(UI)을 끌어서도 옮긴다: BeginSelectionMove → UpdateSelectionMove → EndSelectionMove.
//       이동 버튼으로 옮길 때는 맵 드래그와 달리 선택을 유지하고, 끄는 동안 아이콘 위치(앵커)도 옮겨 갈 칸을 따라간다 (사용자 결정).
//       잡은 지점과 칸 가운데의 차이(_moveGrabOffset)를 빼서, 손가락이 이동 버튼을 잡은 채로 칸이 따라오게 한다.
//       이동 버튼을 탭하면 탭 이동 모드(IsTapMoveArmed)가 켜지고, 다음 맵 탭 칸으로 옮긴 뒤 선택을 그 칸으로 옮긴다.
//       편집 중에는 지금 출발 방향 화살표가 늘 보인다. 공을 누르거나 탭하면 화살표 4개가 뜬다(IsChoosingDirection).
//       누른 채 끌면 미는 방향 화살표가 강조되고(HoverDirection), 떼면 그 방향으로 정한다. 탭으로 연 화살표는 공을 다시 탭하면 닫힌다.
//       화살표가 열려 있으면 공 중심 기준 X자로 나눈 네 영역 중 커서가 있는 쪽을 강조하고, 그 영역을 탭하면 그 방향으로 정한다.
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
        // 이동 버튼(UI)을 끄는 손가락의 화면 좌표. 맵에서 바로 끄는 경우는 null이고 입력 라우터의 위치를 쓴다
        private Vector2? _selectionMovePointer;
        // 이동 버튼을 잡은 맵 위치 - 선택된 칸 가운데 (월드 좌표)
        private Vector3 _moveGrabOffset;
        // 이동 버튼을 탭해 다음 맵 탭을 기다리는 중인지
        private bool _isTapMoveArmed;
        // 공을 탭하거나 눌러 방향 화살표 4개를 띄운 상태인지
        private bool _isChoosingDirection;
        // 이번 누름으로 화살표를 열었는지 (그대로 떼면 탭이라도 닫지 않는다)
        private bool _ballPressOpened;
        // 공 스와이프 중 미리 보여 줄 방향
        private Vector2Int? _swipePreview;
        // 화살표가 열려 있을 때 커서가 가리키는 방향
        private Vector2Int? _hoverPreview;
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
        // 이동 버튼(UI)을 끌어서 옮기는 중인지 (이때는 아이콘이 옮겨 갈 칸을 따라간다)
        public bool IsMovingByHandle => _isMovingSelection && _selectionMovePointer.HasValue;
        // 이동 버튼 탭으로 옮길 칸을 기다리는 중인지 (이동 아이콘 강조 표시)
        public bool IsTapMoveArmed => _isTapMoveArmed && _isEditable && _selectedCell.HasValue;
        // 공 방향 화살표를 띄울지
        public bool IsChoosingDirection => _isChoosingDirection && _isEditable && _map != null;

        // 아이콘을 붙일 칸: 이동 버튼을 끄는 중이면 옮겨 갈 칸, 아니면 선택된 칸
        private Vector3Int? ActionCell
        {
            get
            {
                if (IsMovingByHandle && TryGetSelectionMovePointer(out Vector2 screen)) return ScreenToCell(screen);
                return _selectedCell;
            }
        }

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
            Vector3Int cell = ActionCell.Value;
            Vector3 bottomLeft = grid.CellToWorld(cell);
            Vector3 topLeft = grid.CellToWorld(cell + Vector3Int.up);
            leftScreen = _cameraController.WorldToScreen((bottomLeft + topLeft) * 0.5f);
            return true;
        }

        // 편집 중이고 맵에서 고른 오브젝트를 회전할 수 있는지 (회전 아이콘 표시 조건)
        public bool CanRotateSelected => _isEditable && _map != null && _selectedCell.HasValue
            && _map.GetObjectAt(_selectedCell.Value) is IRotatable rotatable && rotatable.CanRotate;

        // 선택된 칸의 오른쪽 변 가운데를 화면 좌표로 구한다 (회전 아이콘 위치)
        public bool TryGetSelectionRightAnchor(out Vector2 rightScreen)
        {
            rightScreen = default;
            if (!_isEditable || _map == null || !_selectedCell.HasValue) return false;

            MapGrid grid = _map.MapGrid;
            Vector3Int cell = ActionCell.Value;
            Vector3 bottomRight = grid.CellToWorld(cell + Vector3Int.right);
            Vector3 topRight = grid.CellToWorld(cell + new Vector3Int(1, 1, 0));
            rightScreen = _cameraController.WorldToScreen((bottomRight + topRight) * 0.5f);
            return true;
        }

        // 이동 버튼 끌기 시작: 맵에서 고른 오브젝트를 옮기는 중으로 두고, 잡은 지점과 칸 가운데의 차이를 기억한다
        public bool BeginSelectionMove(Vector2 screenPosition)
        {
            if (!_isEditable || _map == null || !_selectedCell.HasValue) return false;

            _isMovingSelection = true;
            _moveGrabOffset = _cameraController.ScreenToWorld(screenPosition) - CellCenterWorld(_selectedCell.Value);
            _selectionMovePointer = screenPosition;
            return true;
        }

        // 이동 버튼을 끄는 중인 화면 좌표를 기억한다 (미리보기와 아이콘 위치)
        public void UpdateSelectionMove(Vector2 screenPosition)
        {
            if (_isMovingSelection) _selectionMovePointer = screenPosition;
        }

        // 이동 버튼 놓음: 취소가 아니면 옮겨 갈 칸으로 옮기고 선택을 그 칸으로 옮긴다 (못 옮기면 원래 칸 선택 유지)
        public void EndSelectionMove(Vector2 screenPosition, bool canceled)
        {
            if (!_isMovingSelection) return;

            Vector2 target = GrabbedToCellScreen(screenPosition);
            _isMovingSelection = false;
            _selectionMovePointer = null;
            if (canceled || !_selectedCell.HasValue) return;

            _isTapMoveArmed = false;
            Vector3Int toCell = ScreenToCell(target);
            if (toCell != _selectedCell.Value && Execute(new MoveCommand(_selectedCell.Value, toCell))) SetPlacedSelection(toCell);
        }

        // 이동 버튼 탭: 탭 이동 모드를 켜거나 끈다
        public void ToggleTapMove()
        {
            _isTapMoveArmed = _isEditable && _selectedCell.HasValue && !_isTapMoveArmed;
        }

        // 공 방향 화살표 탭: 그 방향으로 정하고 화살표를 닫는다
        public bool SetBallDirection(Vector2Int direction)
        {
            _isChoosingDirection = false;
            return Execute(new SetDirectionCommand(_inGameManager, direction));
        }

        // 지금 출발 방향 (선택 완료 화살표)
        public Vector2Int CurrentDirection => _inGameManager.StartDirection;
        // 고르려는 방향 (선택 예정 화살표): 공 스와이프 중이면 미는 방향, 화살표가 열려 있으면 커서가 있는 영역
        public Vector2Int? HoverDirection => _swipePreview ?? _hoverPreview;

        // 화살표가 열려 있을 때 커서(손가락) 위치로 고르려는 방향을 갱신한다. 공 칸 위거나 위치가 없으면 비운다
        public void UpdateDirectionHover(Vector2 screenPosition, bool hasPointer)
        {
            _hoverPreview = null;
            if (!IsChoosingDirection || !hasPointer || _map.MapGrid.IsSpawnCell(ScreenToCell(screenPosition))) return;
            if (TryGetDirectionFromBall(screenPosition, out Vector2Int direction)) _hoverPreview = direction;
        }

        // 공 중심에서 화면 좌표까지를 X자로 나눈 네 영역 중 어느 방향인지 구한다
        private bool TryGetDirectionFromBall(Vector2 screenPosition, out Vector2Int direction)
        {
            // 공은 바닥보다 떠 있으므로, 화살표와 같은 기준인 바닥의 공 칸 가운데에서 나눈다 (기울어진 카메라에서도 타일과 맞음)
            Vector3 spawnCenter = CellCenterWorld(_map.MapGrid.SpawnCell);
            return TryGetSwipeDirection(_cameraController.WorldToScreen(spawnCenter), screenPosition, out direction);
        }

        // 공 칸 네 변의 가운데를 화면 좌표로 구한다 (방향 화살표 위치). 편집 중에는 항상 (지금 방향 화살표는 늘 보인다)
        // 방향 화살표 하나가 놓일 타일의 화면 모양: 가운데 위치, 바깥 방향 각도(도), 진행 방향 길이와 옆 방향 길이(픽셀)
        public struct ArrowAnchor
        {
            // 공 칸 가운데 (화살표를 공 쪽으로 당길 때의 기준)
            public Vector2 Origin;
            public Vector2 Position;
            public float Angle;
            public float AlongSize;
            public float AcrossSize;
        }

        private static readonly Vector3Int[] ArrowDirections = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };

        // 공 칸의 위·아래·왼쪽·오른쪽 이웃 타일의 화면 모양을 anchors(4칸)에 채운다 (사용자 결정: 배치 타일 기준)
        // 기울어진 카메라(맵별 각도)에서도 화살표가 타일 위에 놓인 것처럼 격자 방향을 가리키고, 원근만큼 줄어든다
        // 편집 중에는 항상 참이다 (지금 방향 화살표는 늘 보인다)
        public bool TryGetBallArrowAnchors(ArrowAnchor[] anchors)
        {
            if (!_isEditable || _map == null || anchors == null || anchors.Length < 4) return false;

            Vector3Int spawn = _map.MapGrid.SpawnCell;
            Vector2 origin = _cameraController.WorldToScreen(CellCenterWorld(spawn));
            for (int i = 0; i < 4; i++)
            {
                Vector3Int dir = ArrowDirections[i];
                Vector3Int side = new Vector3Int(-dir.y, dir.x, 0);
                Vector3 center = CellCenterWorld(spawn + dir);
                Vector3 halfAlong = (CellCenterWorld(spawn + dir * 2) - CellCenterWorld(spawn)) * 0.25f;
                Vector3 halfAcross = (CellCenterWorld(spawn + dir + side) - CellCenterWorld(spawn + dir - side)) * 0.25f;

                Vector2 along = (Vector2)_cameraController.WorldToScreen(center + halfAlong) - (Vector2)_cameraController.WorldToScreen(center - halfAlong);
                Vector2 across = (Vector2)_cameraController.WorldToScreen(center + halfAcross) - (Vector2)_cameraController.WorldToScreen(center - halfAcross);
                anchors[i] = new ArrowAnchor
                {
                    Origin = origin,
                    Position = _cameraController.WorldToScreen(center),
                    Angle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg,
                    AlongSize = along.magnitude,
                    AcrossSize = across.magnitude,
                };
            }
            return true;
        }


        // 이동 버튼을 끄는 중이면 옮겨 갈 칸 가운데의 화면 좌표를 준다 (UI 끌기라 입력 라우터에는 위치가 없다)
        public bool TryGetSelectionMovePointer(out Vector2 screenPosition)
        {
            bool moving = _isMovingSelection && _selectionMovePointer.HasValue;
            screenPosition = moving ? GrabbedToCellScreen(_selectionMovePointer.Value) : default;
            return moving;
        }

        // 이동 버튼을 잡은 손가락 위치를, 잡은 차이만큼 되돌려 칸 가운데가 올 화면 좌표로 바꾼다
        private Vector2 GrabbedToCellScreen(Vector2 screenPosition)
        {
            return _cameraController.WorldToScreen(_cameraController.ScreenToWorld(screenPosition) - _moveGrabOffset);
        }

        // 칸 가운데의 월드 좌표
        private Vector3 CellCenterWorld(Vector3Int cell)
        {
            MapGrid grid = _map.MapGrid;
            return (grid.CellToWorld(cell) + grid.CellToWorld(cell + new Vector3Int(1, 1, 0))) * 0.5f;
        }

        // 선택된 칸의 위쪽 변 가운데를 화면 좌표로 구한다 (이동 아이콘 위치)
        public bool TryGetSelectionTopAnchor(out Vector2 topScreen)
        {
            topScreen = default;
            if (!_isEditable || _map == null || !_selectedCell.HasValue) return false;

            MapGrid grid = _map.MapGrid;
            Vector3Int cell = ActionCell.Value;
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
            _inputRouter.BallSwiped += HandleBallSwiped;
            _inputRouter.BallPressed += HandleBallPressed;
            _inputRouter.BallSwipeMoved += HandleBallSwipeMoved;
            _inputRouter.BallSwipeCanceled += HandleBallSwipeCanceled;
            _inputRouter.SetBallHitTest(IsOverBall);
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
            _inputRouter.BallSwiped -= HandleBallSwiped;
            _inputRouter.BallPressed -= HandleBallPressed;
            _inputRouter.BallSwipeMoved -= HandleBallSwipeMoved;
            _inputRouter.BallSwipeCanceled -= HandleBallSwipeCanceled;
            _inputRouter.SetBallHitTest(null);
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

        // 맵에서 고른 배치 오브젝트 선택과 공 방향 화살표를 푼다 (다른 기능을 쓰면 불린다)
        public void ClearPlacedSelection()
        {
            _isChoosingDirection = false;
            _swipePreview = null;
            _hoverPreview = null;
            _isTapMoveArmed = false;
            _isMovingSelection = false;
            _selectionMovePointer = null;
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
            // 방향 화살표는 맵을 탭하면 닫힌다 (공을 다시 탭해도 닫힌다)
            bool wasChoosingDirection = _isChoosingDirection;
            _isChoosingDirection = false;

            // 화살표가 열려 있으면 공 밖 어디를 탭해도 그 영역(X자로 나눈 네 방향)의 방향으로 정한다
            if (wasChoosingDirection && !_map.MapGrid.IsSpawnCell(cell))
            {
                bool found = TryGetDirectionFromBall(screenPosition, out Vector2Int direction);
                ClearPlacedSelection();
                _ballPressOpened = false;
                if (found) Execute(new SetDirectionCommand(_inGameManager, direction));
                return;
            }

            // 놓은 오브젝트를 빠르게 두 번 탭하면 걷어서 목록으로 돌려보낸다
            if (IsDoubleTap(cell))
            {
                Execute(new RemoveCommand(cell));
                ClearPlacedSelection();
                return;
            }

            if (_map.MapGrid.IsSpawnCell(cell))
            {
                // 이번 누름으로 연 화살표는 그대로 두고, 이미 열려 있던 화살표는 닫는다
                bool keepOpen = _ballPressOpened || !wasChoosingDirection;
                ClearPlacedSelection();
                _isChoosingDirection = keepOpen;
                _ballPressOpened = false;
                return;
            }
            _ballPressOpened = false;

            if (_selectedCell.HasValue)
            {
                if (_isTapMoveArmed) HandleTapMove(cell);
                else HandleTapWhileSelected(cell);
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

        // 탭 이동 모드의 맵 탭: 놓을 수 있는 칸 = 옮기고 그 칸 선택, 다른 배치 오브젝트 = 선택 변경, 그 밖 = 모드만 끔 (선택 유지)
        private void HandleTapMove(Vector3Int cell)
        {
            _isTapMoveArmed = false;
            Vector3Int fromCell = _selectedCell.Value;
            if (cell == fromCell) return;
            if (_map.IsPlacedByPlayer(cell)) SelectPlaced(cell);
            else if (_map.MapGrid.CanPlace(cell) && Execute(new MoveCommand(fromCell, cell))) SetPlacedSelection(cell);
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

            _isTapMoveArmed = false;
            _selectedCell = cell;
            PlacedSelectionChanged?.Invoke(cell);
        }

        // 입력 라우터의 오브젝트 드래그 판정: 편집 중 플레이어가 놓은 칸 위에서 누른 경우 (선택하지 않았어도)
        private bool IsOverPlacedObject(Vector2 screenPosition)
        {
            return _isEditable && _map != null && _map.IsPlacedByPlayer(ScreenToCell(screenPosition));
        }

        // 입력 라우터의 공 스와이프 판정: 편집 중 공(스폰 칸) 위에서 누른 경우
        private bool IsOverBall(Vector2 screenPosition)
        {
            return _isEditable && _map != null && _map.MapGrid.IsSpawnCell(ScreenToCell(screenPosition));
        }

        // 공을 누름: 바로 화살표 4개를 띄운다 (이미 떠 있으면 그대로)
        private void HandleBallPressed(Vector2 screenPosition)
        {
            if (!_isEditable || _map == null) return;
            _ballPressOpened = !_isChoosingDirection;
            if (_isChoosingDirection) return;
            ClearPlacedSelection();
            _isChoosingDirection = true;
        }

        // 공 스와이프 중: 미는 방향 화살표를 강조한다
        private void HandleBallSwipeMoved(Vector2 startScreen, Vector2 currentScreen)
        {
            if (!_isEditable || _map == null) return;
            if (TryGetSwipeDirection(startScreen, currentScreen, out Vector2Int direction)) _swipePreview = direction;
        }

        // 공 스와이프가 놓이지 않고 끝남: 미리보기와 화살표를 닫는다
        private void HandleBallSwipeCanceled()
        {
            _swipePreview = null;
            _isChoosingDirection = false;
            _ballPressOpened = false;
        }

        // 공 스와이프를 뗌: 그 방향으로 정하고 화살표를 닫는다
        private void HandleBallSwiped(Vector2 startScreen, Vector2 endScreen)
        {
            _ballPressOpened = false;
            if (!_isEditable || _map == null) return;
            bool found = TryGetSwipeDirection(startScreen, endScreen, out Vector2Int direction);
            ClearPlacedSelection();
            if (found) Execute(new SetDirectionCommand(_inGameManager, direction));
        }

        // 누른 곳에서 지금 곳까지를 맵 격자 축으로 나눠 더 크게 움직인 축의 방향을 구한다
        private bool TryGetSwipeDirection(Vector2 startScreen, Vector2 endScreen, out Vector2Int direction)
        {
            direction = default;
            MapGrid grid = _map.MapGrid;
            Vector3Int spawn = grid.SpawnCell;
            Vector3 origin = grid.CellToWorld(spawn);
            Vector3 xAxis = (grid.CellToWorld(spawn + Vector3Int.right) - origin).normalized;
            Vector3 yAxis = (grid.CellToWorld(spawn + Vector3Int.up) - origin).normalized;
            Vector3 delta = _cameraController.ScreenToWorld(endScreen) - _cameraController.ScreenToWorld(startScreen);
            float x = Vector3.Dot(delta, xAxis);
            float y = Vector3.Dot(delta, yAxis);
            if (Mathf.Approximately(x, 0f) && Mathf.Approximately(y, 0f)) return false;

            direction = Mathf.Abs(x) >= Mathf.Abs(y)
                ? (x > 0f ? Vector2Int.right : Vector2Int.left)
                : (y > 0f ? Vector2Int.up : Vector2Int.down);
            return true;
        }

        // 놓은 오브젝트 드래그 시작: 선택되지 않은 오브젝트면 먼저 고른 뒤 옮긴다
        private void HandleObjectDragStarted(Vector2 screenPosition)
        {
            _isChoosingDirection = false;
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
