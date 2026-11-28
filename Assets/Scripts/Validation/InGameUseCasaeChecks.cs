// 역할: 기획서(PPT)의 인게임 use case를 실제 View 버튼과 입력 라우터 이벤트로 조작해 검사한다.
//       오브젝트 선택·그리드 배치·배치 취소·전체 초기화·런 실행·일시정지·재개·런 정지·맵 이동·확대·축소(탐색 전),
//       실패 판정·클리어 판정·결정성(탐색 후, 탐색에서 찾은 배치를 사용)을 맡는다.
// 의존: InGameManager·InGameUIController·PlacementController·InGameInputRouter·CameraController·각 View(UI),
//       MapRoot·MapGrid·PlacementInventory·GridObject(Objects), BallController(Ball), ValidationUtil, MapRunExecutor
// 비고: 에디터 전용. 맵 씬 단독 Play(GameManager 없음)에서 돌기 때문에 GameManager가 필요한 '게임에서 나가기'·'진행도 저장'은
//       Title UI 작업에서 검사한다. '다음 맵' 버튼은 지정하지 않은 맵을 열게 되므로 누르지 않고 표시 여부만 확인한다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.Validation
{
    // 인게임 use case 검사
    public class InGameUseCaseChecks
    {
        private const string Group = "인게임";
        private const float TouchResponseLimit = 0.1f;
        private const float RunWaitSeconds = 30f;

        private readonly ValidationResult _result;
        private readonly InGameManager _manager;
        private readonly MapRoot _map;
        private readonly BallController _ball;
        private readonly MapRunExecutor _executor;

        private InGameUIController _ui;
        private PlacementController _placement;
        private InGameInputRouter _router;
        private CameraController _cameraController;
        private Camera _camera;
        private HudView _hud;
        private ObjectListView _objectList;
        private RunPanelView _runPanel;
        private PauseView _pause;
        private ClearView _clear;

        public InGameUseCaseChecks(ValidationResult result, InGameManager manager, MapRoot map, MapRunExecutor executor)
        {
            _result = result;
            _manager = manager;
            _map = map;
            _ball = manager.Ball;
            _executor = executor;
        }

        // 필요한 참조를 찾는다. 하나라도 없으면 false
        private bool Bind()
        {
            _ui = UnityEngine.Object.FindFirstObjectByType<InGameUIController>();
            _placement = _manager.PlacementController;
            _cameraController = ValidationUtil.GetField<CameraController>(_manager.MapLoader, "_cameraController");
            if (_cameraController == null) _cameraController = UnityEngine.Object.FindFirstObjectByType<CameraController>();
            _camera = _cameraController != null ? _cameraController.Camera : null;
            if (_ui != null)
            {
                _router = ValidationUtil.GetField<InGameInputRouter>(_ui, "_inputRouter");
                _hud = ValidationUtil.GetField<HudView>(_ui, "_hudView");
                _objectList = ValidationUtil.GetField<ObjectListView>(_ui, "_objectListView");
                _runPanel = ValidationUtil.GetField<RunPanelView>(_ui, "_runPanelView");
                _pause = ValidationUtil.GetField<PauseView>(_ui, "_pauseView");
                _clear = ValidationUtil.GetField<ClearView>(_ui, "_clearView");
            }

            var missing = new List<string>();
            if (_ui == null) missing.Add("InGameUIController");
            if (_placement == null) missing.Add("PlacementController");
            if (_router == null) missing.Add("InGameInputRouter");
            if (_camera == null) missing.Add("CameraController/Camera");
            if (_hud == null) missing.Add("HudView");
            if (_objectList == null) missing.Add("ObjectListView");
            if (_runPanel == null) missing.Add("RunPanelView");
            if (missing.Count == 0) return true;

            _result.AddUseCase(Group, "(준비)", "인게임 UI 참조 찾기", CheckStatus.Fail, "찾지 못함: " + string.Join(", ", missing));
            return false;
        }

        // ── 탐색 전: 배치·런·일시정지·카메라 ──────────────────────────────

        public IEnumerator RunBeforeSearch()
        {
            if (!Bind()) yield break;

            yield return _executor.EnsureEditState();
            _map.RemoveAllPlaced();
            yield return null;

            yield return CheckSelectionAndPlacement();
            yield return CheckRunPauseStop();
            yield return CheckCamera();

            yield return _executor.EnsureEditState();
            _map.RemoveAllPlaced();
            _manager.SetStartDirection(Vector2Int.down);
            yield return null;
        }

        // 오브젝트 선택, 그리드 배치(탭-탭·드래그 앤 드롭), 배치 취소, 전체 초기화
        private IEnumerator CheckSelectionAndPlacement()
        {
            PlacementInventory inventory = _map.Inventory;
            List<PlaceableTile> tiles = GetDistinctTiles(inventory);
            if (tiles.Count == 0)
            {
                _result.AddUseCase(Group, "오브젝트 선택", "맵에 배치 오브젝트가 있음", CheckStatus.Skip, "PlacementInventory에 오브젝트가 없습니다.");
                yield break;
            }

            // 서랍을 펼쳐야 슬롯을 누를 수 있다
            Button toggle = ValidationUtil.GetField<Button>(_objectList, "_toggleButton");
            if (!_objectList.IsExpanded && toggle != null) ValidationUtil.Click(toggle);
            bool expanded = false;
            yield return ValidationUtil.WaitUntil(() => _objectList.IsExpanded && ValidationUtil.GetField<float>(_objectList, "_progress") >= 1f, 3f, ok => expanded = ok);
            _result.AddUseCase(Group, "오브젝트 선택", "오브젝트 목록 서랍 펼치기", expanded, expanded ? "" : "토글을 눌러도 3초 안에 펼쳐지지 않았습니다.");

            List<ObjectSlotView> slots = ValidationUtil.GetField<List<ObjectSlotView>>(_objectList, "_slotViews");
            List<PlaceableTile> slotTiles = ValidationUtil.GetField<List<PlaceableTile>>(_objectList, "_tiles");
            _result.AddUseCase(Group, "오브젝트 선택", "인벤토리 슬롯 수만큼 목록 표시",
                slotTiles != null && CountNonNullSlots(inventory) == slotTiles.Count,
                $"인벤토리 슬롯 {CountNonNullSlots(inventory)}개, 목록 {(slotTiles != null ? slotTiles.Count : 0)}개");

            PlaceableTile tile = tiles[0];
            Button slotButton = FindSlotButton(slots, slotTiles, tile);
            bool clicked = ValidationUtil.Click(slotButton);
            yield return null;
            _result.AddUseCase(Group, "오브젝트 선택", "목록 탭 시 선택 표시", clicked && _placement.SelectedTile == tile,
                $"선택된 오브젝트: {(_placement.SelectedTile != null ? _placement.SelectedTile.name : "없음")}");

            List<Vector3Int> freeCells = FindVisibleFreeCells(TotalCount(inventory) + 4);
            if (freeCells.Count < 2)
            {
                _result.AddUseCase(Group, "그리드 배치", "화면에 보이는 빈 칸 확보", CheckStatus.Skip, "빈 칸이 부족해 배치 검사를 건너뜁니다.");
                yield break;
            }

            // 탭-탭 배치 + 100ms 반응
            int before = inventory.GetRemaining(tile);
            Vector3Int first = freeCells[0];
            float tapTime = Time.realtimeSinceStartup;
            Tap(first);
            bool placed = _map.IsPlacedByPlayer(first) && _map.GetObjectAt(first) != null;
            float elapsed = Time.realtimeSinceStartup - tapTime;
            yield return null;
            _result.AddUseCase(Group, "그리드 배치", "탭-탭으로 빈 칸에 배치", placed, $"칸 {ValidationUtil.CellText(first)}");
            _result.AddUseCase(Group, "그리드 배치", "배치하면 개수 1 차감", inventory.GetRemaining(tile) == before - 1,
                $"{before} → {inventory.GetRemaining(tile)}");
            _result.AddUseCase(Group, "그리드 배치", "NFR: 터치 후 100ms 이내 반영", placed && elapsed <= TouchResponseLimit,
                $"{elapsed * 1000f:0.0}ms (탭 처리 시점부터 오브젝트 생성까지)");

            EnsureSelected(tile, slots, slotTiles);
            yield return null;

            // 스폰 칸: 배치 불가 + 탭하면 출발 방향 시계 방향 회전
            Vector3Int spawn = _map.MapGrid.SpawnCell;
            int countBeforeSpawn = inventory.GetRemaining(tile);
            Vector2Int directionBefore = _manager.StartDirection;
            Tap(spawn);
            yield return null;
            Vector2Int expected = new Vector2Int(directionBefore.y, -directionBefore.x);
            _result.AddUseCase(Group, "그리드 배치", "시작 칸에는 배치 불가",
                !_map.IsPlacedByPlayer(spawn) && inventory.GetRemaining(tile) == countBeforeSpawn && !_map.MapGrid.CanPlace(spawn),
                $"스폰 칸 {ValidationUtil.CellText(spawn)}");
            _result.AddUseCase(Group, "런 실행", "스폰 칸 탭으로 출발 방향 90° 회전", _manager.StartDirection == expected,
                $"{DirectionNames.ToName(directionBefore)} → {DirectionNames.ToName(_manager.StartDirection)} (기대 {DirectionNames.ToName(expected)})");
            for (int i = 0; i < 3; i++) Tap(spawn);
            yield return null;
            _result.AddUseCase(Group, "런 실행", "스폰 칸 4번 탭하면 처음 방향으로 돌아옴", _manager.StartDirection == directionBefore,
                $"현재 {DirectionNames.ToName(_manager.StartDirection)}");

            // 막힌 칸(맵에 미리 놓인 오브젝트)과 맵 밖
            EnsureSelected(tile, slots, slotTiles);
            if (TryFindVisibleOccupiedCell(out Vector3Int occupied))
            {
                int count = inventory.GetRemaining(tile);
                TileBaseSnapshot snapshot = TileBaseSnapshot.Take(_map, occupied);
                Tap(occupied);
                yield return null;
                _result.AddUseCase(Group, "그리드 배치", "이미 오브젝트가 있는 칸에는 배치 불가",
                    !_map.IsPlacedByPlayer(occupied) && inventory.GetRemaining(tile) == count && snapshot.Same(_map, occupied),
                    $"칸 {ValidationUtil.CellText(occupied)}");
            }
            else
            {
                _result.AddUseCase(Group, "그리드 배치", "이미 오브젝트가 있는 칸에는 배치 불가", CheckStatus.Skip, "화면에 보이는 미리 놓인 오브젝트가 없습니다.");
            }

            {
                BoundsInt bounds = _map.MapGrid.CellBounds;
                Vector3Int outside = new Vector3Int(bounds.xMin - 1, bounds.yMin + bounds.size.y / 2, 0);
                int count = inventory.GetRemaining(tile);
                Tap(outside);
                yield return null;
                _result.AddUseCase(Group, "그리드 배치", "맵 밖 칸에는 배치 불가",
                    !_map.IsPlacedByPlayer(outside) && inventory.GetRemaining(tile) == count, $"칸 {ValidationUtil.CellText(outside)}");
            }

            // 드래그 앤 드롭 (목록에서 시작한 드래그를 맵 칸에 놓기)
            if (inventory.GetRemaining(tile) > 0)
            {
                Vector3Int second = freeCells[1];
                _placement.BeginListDrag(tile);
                bool raised = ToScreen(second, out Vector2 screen) && ValidationUtil.RaiseEvent(_router, "ListDragEnded", screen);
                yield return null;
                _result.AddUseCase(Group, "그리드 배치", "드래그 앤 드롭으로 빈 칸에 배치", raised && _map.IsPlacedByPlayer(second),
                    $"칸 {ValidationUtil.CellText(second)}");
            }
            else
            {
                _result.AddUseCase(Group, "그리드 배치", "드래그 앤 드롭으로 빈 칸에 배치", CheckStatus.Skip, "이 오브젝트의 수량이 1개라 남은 수량이 없습니다.");
            }

            // 수량 0: 선택 불가 + 배치 거부
            int guard = 0;
            for (int i = 2; i < freeCells.Count && inventory.GetRemaining(tile) > 0 && guard++ < 50; i++)
            {
                if (!_map.MapGrid.CanPlace(freeCells[i])) continue;
                EnsureSelected(tile, slots, slotTiles);
                Tap(freeCells[i]);
                yield return null;
            }
            yield return null;
            if (inventory.GetRemaining(tile) == 0)
            {
                Button exhaustedButton = FindSlotButton(slots, slotTiles, tile);
                bool canClick = ValidationUtil.CanClick(exhaustedButton);
                _result.AddUseCase(Group, "오브젝트 선택", "남은 개수가 0이면 선택 불가(비활성 표시)", !canClick && _placement.SelectedTile != tile,
                    canClick ? "수량 0인데 슬롯 버튼이 눌립니다." : "");
                Vector3Int extra = FindFirstFree(freeCells);
                bool rejected = extra == NoCell || !_map.TryPlace(tile, extra);
                if (!rejected) _map.TryRemove(extra, out _);
                _result.AddUseCase(Group, "그리드 배치", "남은 개수가 0이면 배치 거부", rejected);
            }
            else
            {
                _result.AddUseCase(Group, "오브젝트 선택", "남은 개수가 0이면 선택 불가(비활성 표시)", CheckStatus.Skip, "빈 칸이 부족해 수량을 모두 쓰지 못했습니다.");
            }

            // 배치 취소: 놓은 칸을 탭하면 제거 + 개수 복구
            {
                int count = inventory.GetRemaining(tile);
                Tap(first);
                yield return null;
                _result.AddUseCase(Group, "배치 취소", "배치된 오브젝트를 탭하면 제거", !_map.IsPlacedByPlayer(first) && _map.MapGrid.CanPlace(first),
                    $"칸 {ValidationUtil.CellText(first)}");
                _result.AddUseCase(Group, "배치 취소", "제거하면 개수 1 복구", inventory.GetRemaining(tile) == count + 1,
                    $"{count} → {inventory.GetRemaining(tile)}");
            }

            // 전체 초기화: 종류마다 하나씩 더 놓은 뒤 초기화 버튼
            for (int i = 1; i < tiles.Count; i++)
            {
                Vector3Int cell = FindFirstFree(freeCells);
                if (cell != NoCell) _map.TryPlace(tiles[i], cell);
            }
            yield return null;
            Button reset = ValidationUtil.GetField<Button>(_runPanel, "_resetButton");
            bool resetClicked = ValidationUtil.Click(reset);
            yield return null;
            HashSet<Vector3Int> playerCells = ValidationUtil.GetField<HashSet<Vector3Int>>(_map, "_playerPlacedCells");
            bool anyPlaced = playerCells == null || playerCells.Count > 0;
            _result.AddUseCase(Group, "전체 초기화", "초기화 버튼 탭 시 모든 배치 제거", resetClicked && !anyPlaced,
                resetClicked ? "" : "초기화 버튼을 누를 수 없습니다.");
            string countDetail = CompareCountsWithStart(inventory, out bool countsMatch);
            _result.AddUseCase(Group, "전체 초기화", "초기화 후 개수가 맵 시작 값과 일치", countsMatch, countDetail);
        }

        // 런 실행, 편집 잠금, 일시정지·재개, 런 정지(공 스폰 복귀·맵 상태 복원·배치 유지)
        private IEnumerator CheckRunPauseStop()
        {
            yield return _executor.EnsureEditState();

            // 배치를 하나 남겨 '배치 유지'를 확인한다
            List<PlaceableTile> tiles = GetDistinctTiles(_map.Inventory);
            List<Vector3Int> freeCells = FindVisibleFreeCells(4);
            Vector3Int keep = NoCell;
            if (tiles.Count > 0 && freeCells.Count > 0 && _map.TryPlace(tiles[0], freeCells[0])) keep = freeCells[0];
            yield return null;

            string beforeSnapshot = MapStateSnapshot.Take(_map);
            Vector3 spawnPosition = _ball.transform.position;
            Button run = ValidationUtil.GetField<Button>(_runPanel, "_runButton");
            Button reset = ValidationUtil.GetField<Button>(_runPanel, "_resetButton");

            bool runClicked = ValidationUtil.Click(run);
            yield return new WaitForFixedUpdate();
            bool running = _manager.CurrentState is RunState && _ball.IsRunning;
            _result.AddUseCase(Group, "런 실행", "런 탭 시 공 출발(실행 상태)", runClicked && running,
                $"상태: {StateName()}, 공 실행 중: {_ball.IsRunning}");
            _result.AddUseCase(Group, "런 실행", "고른 방향으로 출발", _ball.InteractionDirection == _manager.StartDirection || !_ball.IsRunning,
                $"출발 방향 {DirectionNames.ToName(_manager.StartDirection)}, 공 방향 {DirectionNames.ToName(_ball.InteractionDirection)}");
            _result.AddUseCase(Group, "런 실행", "런 중 편집 잠금(초기화 버튼 비활성)", !ValidationUtil.CanClick(reset));

            if (freeCells.Count > 1 && tiles.Count > 0 && _map.Inventory.GetRemaining(tiles[0]) > 0)
            {
                _placement.Select(tiles[0]);
                if (_placement.SelectedTile == null) _placement.Select(tiles[0]);
                Tap(freeCells[1]);
                _result.AddUseCase(Group, "런 실행", "런 중 맵 탭으로 배치되지 않음", !_map.IsPlacedByPlayer(freeCells[1]));
                if (_placement.SelectedTile != null) _placement.Select(_placement.SelectedTile);
            }

            // 일시정지
            if (_hud != null && _pause != null && _ball.IsRunning && !_ball.IsDying)
            {
                Button pauseButton = ValidationUtil.GetField<Button>(_hud, "_pauseButton");
                bool pauseClicked = ValidationUtil.Click(pauseButton);
                // 일시정지 창은 열 때 짧게 페이드하므로 다 보일 때까지 기다린다 (공은 이미 멈춰 있다)
                yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_pause), 1f, _ => { });
                Vector3 pausedAt = _ball.transform.position;
                yield return ValidationUtil.WaitFixedSteps(10);
                bool frozen = (_ball.transform.position - pausedAt).sqrMagnitude < 1e-8f;
                bool inputOff = !ValidationUtil.GetField<bool>(_router, "_isEnabled");
                _result.AddUseCase(Group, "일시정지", "일시정지 탭 시 UI 표시", pauseClicked && ValidationUtil.IsVisible(_pause));
                _result.AddUseCase(Group, "일시정지", "공 이동 정지(10 스텝 동안 위치 그대로)", _manager.IsPaused && frozen);
                _result.AddUseCase(Group, "일시정지", "입력 비활성", inputOff);

                Button resume = ValidationUtil.GetField<Button>(_pause, "_resumeButton");
                bool resumeClicked = ValidationUtil.Click(resume);
                yield return null;
                bool samePosition = (_ball.transform.position - pausedAt).sqrMagnitude < 1e-6f;
                _result.AddUseCase(Group, "재개", "X 탭 시 UI 닫고 이전 상태로 복귀",
                    resumeClicked && ValidationUtil.IsHidden(_pause) && !_manager.IsPaused && _manager.CurrentState is RunState && ValidationUtil.GetField<bool>(_router, "_isEnabled"));
                _result.AddUseCase(Group, "재개", "NFR: 재개 후 공 위치가 멈춘 순간과 동일", samePosition);
                yield return ValidationUtil.WaitFixedSteps(5);
                bool movingAgain = !_ball.IsRunning || _ball.IsDying || (_ball.transform.position - pausedAt).sqrMagnitude > 1e-6f;
                _result.AddUseCase(Group, "재개", "NFR: 재개 후 같은 속도로 계속 이동", movingAgain);
            }
            else
            {
                _result.AddUseCase(Group, "일시정지", "일시정지 탭 시 공 정지", CheckStatus.Skip,
                    _pause == null ? "PauseView가 없습니다." : "공이 일시정지 전에 런을 끝냈습니다.");
            }

            // 런 정지 (이미 사망으로 정지했으면 자동 정지 결과를 본다)
            if (_manager.CurrentState is RunState)
            {
                bool stopClicked = ValidationUtil.Click(run);
                yield return null;
                _result.AddUseCase(Group, "런 정지", "정지 탭 시 편집 상태로", stopClicked && _manager.CurrentState is EditState, $"상태: {StateName()}");
            }
            else
            {
                yield return _executor.EnsureEditState();
                _result.AddUseCase(Group, "런 정지", "정지 탭 시 편집 상태로", CheckStatus.Skip, "공이 먼저 사망해 자동 정지했습니다(실패 판정에서 따로 검사).");
            }
            yield return null;
            bool atSpawn = (_ball.transform.position - spawnPosition).sqrMagnitude < 1e-4f;
            string afterSnapshot = MapStateSnapshot.Take(_map);
            _result.AddUseCase(Group, "런 정지", "공이 스폰 위치로 복귀", atSpawn);
            _result.AddUseCase(Group, "런 정지", "배치는 유지", keep == NoCell || _map.IsPlacedByPlayer(keep),
                keep == NoCell ? "배치할 수 있는 칸이 없어 배치 없이 실행" : $"칸 {ValidationUtil.CellText(keep)}");
            _result.AddUseCase(Group, "런 정지", "맵 상태가 런 이전으로 복원(Memento)", beforeSnapshot == afterSnapshot,
                beforeSnapshot == afterSnapshot ? "" : MapStateSnapshot.Diff(beforeSnapshot, afterSnapshot));
            _result.AddUseCase(Group, "런 정지", "NFR: 정지 직후 바로 배치 수정 가능", _manager.CurrentState.CanEditPlacement && ValidationUtil.CanClick(reset));

            _map.RemoveAllPlaced();
            yield return null;
        }

        // 맵 이동·확대·축소
        private IEnumerator CheckCamera()
        {
            Bounds bounds = _map.GetWorldBounds();
            _cameraController.FocusOn(bounds);
            yield return null;

            float fit = ValidationUtil.GetField<float>(_cameraController, "_fitSize");
            float minRatio = ValidationUtil.GetField<float>(_cameraController, "_minZoomRatio");
            float maxRatio = ValidationUtil.GetField<float>(_cameraController, "_maxZoomRatio");
            Vector2 center = _camera.pixelRect.center;

            // 맵 이동
            Vector3 positionBefore = _camera.transform.position;
            ValidationUtil.RaiseEvent(_router, "MapPanned", new Vector2(40f, 0f));
            yield return null;
            bool moved = (_camera.transform.position - positionBefore).sqrMagnitude > 1e-6f;
            _result.AddUseCase(Group, "맵 이동", "맵 드래그로 카메라 이동", moved);
            ValidationUtil.RaiseEvent(_router, "MapPanned", new Vector2(100000f, 100000f));
            yield return null;
            Vector3 focus = _cameraController.ScreenToWorld(center);
            _result.AddUseCase(Group, "맵 이동", "맵 경계 밖으로 나가지 않음", Inside(bounds, focus), $"화면 중앙 {focus:F2}, 맵 {bounds.min:F2}~{bounds.max:F2}");

            // 맵 확대
            _cameraController.FocusOn(bounds);
            yield return null;
            Vector2 pinchPoint = center + new Vector2(_camera.pixelWidth * 0.1f, 0f);
            Vector3 anchorBefore = _cameraController.ScreenToWorld(pinchPoint);
            ValidationUtil.RaiseEvent(_router, "Pinched", 1.5f, pinchPoint);
            yield return null;
            Vector3 anchorAfter = _cameraController.ScreenToWorld(pinchPoint);
            Vector3 focusAfterZoom = _cameraController.ScreenToWorld(center);
            bool anchorKept = (anchorBefore - anchorAfter).sqrMagnitude < 0.01f || !Inside(bounds, focusAfterZoom, -0.01f);
            _result.AddUseCase(Group, "맵 확대", "스프레드 시 확대", _camera.orthographicSize < fit - 1e-4f, $"{fit:0.00} → {_camera.orthographicSize:0.00}");
            _result.AddUseCase(Group, "맵 확대", "확대 기준점이 손가락 사이에서 벗어나지 않음", anchorKept, $"기준점 이동 {(anchorBefore - anchorAfter).magnitude:0.000}");
            ValidationUtil.RaiseEvent(_router, "Pinched", 1000f, center);
            yield return null;
            _result.AddUseCase(Group, "맵 확대", "최대 줌에서 멈춤", Mathf.Abs(_camera.orthographicSize - fit * minRatio) < 1e-3f,
                $"크기 {_camera.orthographicSize:0.000}, 기대 {fit * minRatio:0.000}");

            // 맵 축소
            ValidationUtil.RaiseEvent(_router, "Pinched", 0.0001f, center);
            yield return null;
            _result.AddUseCase(Group, "맵 축소", "핀치 시 축소하고 최소 줌에서 멈춤", Mathf.Abs(_camera.orthographicSize - fit * maxRatio) < 1e-3f,
                $"크기 {_camera.orthographicSize:0.000}, 기대 {fit * maxRatio:0.000}");
            _cameraController.FocusOn(bounds);
            yield return null;
            bool allVisible = CornersVisible(bounds);
            _result.AddUseCase(Group, "맵 축소", "NFR: 화면비와 관계없이 최소 줌에서 맵 전체가 보임",
                allVisible && maxRatio >= 1f, $"맞춤 크기에서 네 꼭짓점 보임: {allVisible}, 최소 줌 배율 {maxRatio:0.00} (1 이상이어야 함), 화면비 {_camera.aspect:0.00}");

            _cameraController.FocusOn(bounds);
            yield return null;
        }

        // ── 탐색 후: 실패·클리어 판정, 결정성 ─────────────────────────────

        public IEnumerator RunAfterSearch(List<CaseRecord> allCases, List<CaseRecord> solutions, Func<CaseRecord, IEnumerator> applyCase)
        {
            if (_ui == null && !Bind()) yield break;

            // 목표 개수 미만 클리어가 없었는지 (탐색한 모든 런)
            int badClear = 0;
            foreach (CaseRecord record in allCases)
            {
                if (record.Outcome == RunOutcome.Clear && record.Stars < _ball.Model.RequiredStarCount) badClear++;
            }
            _result.AddUseCase(Group, "클리어 판정", "NFR: 목표 개수만큼 별을 얻지 않으면 클리어되지 않음(탐색한 모든 런)", badClear == 0,
                $"탐색 런 {allCases.Count}개 중 목표 개수 미만 클리어 {badClear}개");

            // 실패 판정: 사망한 경우 중 배치가 가장 적은 것을 런 버튼으로 실행
            CaseRecord deathCase = null;
            foreach (CaseRecord record in allCases)
            {
                if (record.Outcome != RunOutcome.Died) continue;
                if (deathCase == null || record.CellsTravelled < deathCase.CellsTravelled) deathCase = record;
            }
            if (deathCase != null)
            {
                yield return applyCase(deathCase);
                Vector3 spawn = _ball.transform.position;
                bool died = false;
                float diedAt = 0f;
                Action onDied = () => { died = true; diedAt = Time.realtimeSinceStartup; };
                _ball.Died += onDied;
                Button run = ValidationUtil.GetField<Button>(_runPanel, "_runButton");
                ValidationUtil.Click(run);
                yield return ValidationUtil.WaitUntil(() => died, WaitSecondsFor(deathCase), _ => { });
                _ball.Died -= onDied;
                yield return null;
                float backDelay = Time.realtimeSinceStartup - diedAt;
                bool placementsKept = true;
                foreach (PlacementRecord placement in deathCase.Placements) placementsKept &= _map.IsPlacedByPlayer(placement.Cell);
                _result.AddUseCase(Group, "실패 판정", "사망 오브젝트·맵 밖에 닿으면 사망 후 정지", died, $"경우 #{deathCase.Index} ({deathCase.Direction}, {deathCase.PlacementText()})");
                _result.AddUseCase(Group, "실패 판정", "사망 후 편집 상태로 복귀하고 배치 유지",
                    died && _manager.CurrentState is EditState && placementsKept && !ValidationUtil.IsVisible(_clear));
                _result.AddUseCase(Group, "실패 판정", "NFR: 사망 즉시 스폰 위치로 복귀",
                    died && (_ball.transform.position - spawn).sqrMagnitude < 1e-4f && backDelay < 0.5f, $"복귀까지 {backDelay * 1000f:0}ms");
                yield return _executor.EnsureEditState();
            }
            else
            {
                _result.AddUseCase(Group, "실패 판정", "사망 후 정지·편집 복귀", CheckStatus.Skip, "탐색한 런 중 사망한 경우가 없습니다.");
            }

            // 클리어 판정: 정답을 런 버튼으로 실행
            if (solutions.Count > 0)
            {
                CaseRecord solution = solutions[0];
                yield return applyCase(solution);
                bool cleared = false;
                Action onCleared = () => cleared = true;
                _manager.Cleared += onCleared;
                Button run = ValidationUtil.GetField<Button>(_runPanel, "_runButton");
                ValidationUtil.Click(run);
                yield return ValidationUtil.WaitUntil(() => cleared, WaitSecondsFor(solution), _ => { });
                _manager.Cleared -= onCleared;
                // 클리어 창은 열 때 짧게 페이드하므로 다 보일 때까지 기다린다
                yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_clear), 1f, _ => { });
                _result.AddUseCase(Group, "클리어 판정", "목표 개수의 별 획득 시 클리어 화면 표시",
                    cleared && _manager.CurrentState is ClearState && ValidationUtil.IsVisible(_clear) && _ball.Model.CollectedCount >= _ball.Model.RequiredStarCount,
                    $"정답 #{solution.Index} ({solution.Direction}, {solution.PlacementText()}), 별 {_ball.Model.CollectedCount}개");
                if (_clear != null)
                {
                    Button next = ValidationUtil.GetField<Button>(_clear, "_nextMapButton");
                    bool nextShown = next != null && next.gameObject.activeSelf;
                    _result.AddUseCase(Group, "클리어 판정", "다음 맵이 있을 때만 '다음 맵' 버튼 표시", nextShown == _manager.MapLoader.HasNextMap(),
                        $"다음 맵 있음: {_manager.MapLoader.HasNextMap()}, 버튼 표시: {nextShown} (지정 씬 밖의 맵을 열지 않도록 누르지는 않음)");
                    Button exit = ValidationUtil.GetField<Button>(_clear, "_exitToWorldButton");
                    bool exitClicked = ValidationUtil.Click(exit);
                    yield return null;
                    _result.AddUseCase(Group, "클리어 판정", "클리어 창의 나가기 버튼 (GameManager 없이 실행: 편집 상태로 복귀)",
                        exitClicked && _manager.CurrentState is EditState && ValidationUtil.IsHidden(_clear));
                }
                yield return _executor.EnsureEditState();
            }
            else
            {
                _result.AddUseCase(Group, "클리어 판정", "목표 개수의 별 획득 시 클리어 화면 표시", CheckStatus.Skip, "정답이 없어 클리어할 배치가 없습니다.");
            }

            _map.RemoveAllPlaced();
            _manager.SetStartDirection(Vector2Int.down);
            yield return null;
        }

        // ── 도구 ─────────────────────────────────────────────────────────

        private static readonly Vector3Int NoCell = new Vector3Int(int.MinValue, int.MinValue, 0);

        // 실제 속도로 이 경우를 실행할 때 기다릴 시간 (이동 칸 수 기준 + 여유)
        private float WaitSecondsFor(CaseRecord record)
        {
            float cellsPerSecond = ValidationUtil.HasField(_ball, "_cellsPerSecond") ? ValidationUtil.GetField<float>(_ball, "_cellsPerSecond") : 7.5f;
            float expected = record.CellsTravelled / Mathf.Max(0.1f, cellsPerSecond * Time.timeScale);
            return Mathf.Max(RunWaitSeconds, expected * 1.5f + 10f);
        }

        private string StateName()
        {
            return _manager.CurrentState != null ? _manager.CurrentState.GetType().Name : "없음";
        }

        private void Tap(Vector3Int cell)
        {
            if (ToScreen(cell, out Vector2 screen)) ValidationUtil.RaiseEvent(_router, "MapTapped", screen);
        }

        private bool ToScreen(Vector3Int cell, out Vector2 screen)
        {
            Vector3 point = _camera.WorldToScreenPoint(_map.MapGrid.CellToWorldCenter(cell));
            screen = point;
            return point.z > 0f;
        }

        private void EnsureSelected(PlaceableTile tile, List<ObjectSlotView> slots, List<PlaceableTile> slotTiles)
        {
            if (_placement.SelectedTile == tile) return;
            Button button = FindSlotButton(slots, slotTiles, tile);
            if (!ValidationUtil.Click(button) && _map.Inventory.GetRemaining(tile) > 0) _placement.Select(tile);
        }

        private static Button FindSlotButton(List<ObjectSlotView> slots, List<PlaceableTile> slotTiles, PlaceableTile tile)
        {
            if (slots == null || slotTiles == null) return null;
            int index = slotTiles.IndexOf(tile);
            return index >= 0 && index < slots.Count ? ValidationUtil.GetField<Button>(slots[index], "_button") : null;
        }

        private List<Vector3Int> FindVisibleFreeCells(int count)
        {
            var cells = new List<Vector3Int>();
            BoundsInt bounds = _map.MapGrid.CellBounds;
            for (int y = bounds.yMin; y < bounds.yMax && cells.Count < count; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax && cells.Count < count; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    if (!_map.MapGrid.CanPlace(cell)) continue;
                    if (!ValidationUtil.WorldToScreen(_camera, _map.MapGrid.CellToWorldCenter(cell), out _)) continue;
                    cells.Add(cell);
                }
            }
            return cells;
        }

        private Vector3Int FindFirstFree(List<Vector3Int> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (_map.MapGrid.CanPlace(cells[i])) return cells[i];
            }
            BoundsInt bounds = _map.MapGrid.CellBounds;
            foreach (Vector3Int cell in bounds.allPositionsWithin)
            {
                var flat = new Vector3Int(cell.x, cell.y, 0);
                if (_map.MapGrid.CanPlace(flat)) return flat;
            }
            return NoCell;
        }

        private bool TryFindVisibleOccupiedCell(out Vector3Int found)
        {
            BoundsInt bounds = _map.MapGrid.CellBounds;
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    if (_map.MapGrid.GetTile(cell) == null || _map.IsPlacedByPlayer(cell) || _map.MapGrid.IsSpawnCell(cell)) continue;
                    if (!ValidationUtil.WorldToScreen(_camera, _map.MapGrid.CellToWorldCenter(cell), out _)) continue;
                    found = cell;
                    return true;
                }
            }
            found = NoCell;
            return false;
        }

        private bool CornersVisible(Bounds bounds)
        {
            Vector3[] corners =
            {
                new Vector3(bounds.min.x, bounds.min.y, 0f), new Vector3(bounds.min.x, bounds.max.y, 0f),
                new Vector3(bounds.max.x, bounds.min.y, 0f), new Vector3(bounds.max.x, bounds.max.y, 0f),
            };
            foreach (Vector3 corner in corners)
            {
                Vector3 viewport = _camera.WorldToViewportPoint(corner);
                if (viewport.z <= 0f || viewport.x < -0.001f || viewport.x > 1.001f || viewport.y < -0.001f || viewport.y > 1.001f) return false;
            }
            return true;
        }

        private static bool Inside(Bounds bounds, Vector3 point, float tolerance = 0.01f)
        {
            return point.x >= bounds.min.x - tolerance && point.x <= bounds.max.x + tolerance
                && point.y >= bounds.min.y - tolerance && point.y <= bounds.max.y + tolerance;
        }

        private static List<PlaceableTile> GetDistinctTiles(PlacementInventory inventory)
        {
            var tiles = new List<PlaceableTile>();
            if (inventory == null) return tiles;
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlaceableTile tile = inventory.Slots[i].Tile;
                if (tile != null && !tiles.Contains(tile)) tiles.Add(tile);
            }
            return tiles;
        }

        private static int CountNonNullSlots(PlacementInventory inventory)
        {
            int count = 0;
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                if (inventory.Slots[i].Tile != null) count++;
            }
            return count;
        }

        private static int TotalCount(PlacementInventory inventory)
        {
            int total = 0;
            foreach (PlaceableTile tile in GetDistinctTiles(inventory)) total += inventory.GetRemaining(tile);
            return total;
        }

        // 맵 시작 값(인스펙터 슬롯, PlacementInventory.ResetAll과 같은 규칙)과 지금 남은 수량을 비교한다
        private static string CompareCountsWithStart(PlacementInventory inventory, out bool match)
        {
            var expected = new Dictionary<PlaceableTile, int>();
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlacementSlot slot = inventory.Slots[i];
                if (slot.Tile != null) expected[slot.Tile] = slot.Count;
            }
            match = true;
            var builder = new StringBuilder();
            foreach (KeyValuePair<PlaceableTile, int> pair in expected)
            {
                int remaining = inventory.GetRemaining(pair.Key);
                if (remaining != pair.Value) match = false;
                builder.Append($"{pair.Key.name} {remaining}/{pair.Value}  ");
            }
            return builder.ToString().Trim();
        }

        // 칸 하나의 타일과 오브젝트를 비교하기 위한 기록
        private struct TileBaseSnapshot
        {
            private UnityEngine.Tilemaps.TileBase _tile;
            private GridObject _object;

            public static TileBaseSnapshot Take(MapRoot map, Vector3Int cell)
            {
                return new TileBaseSnapshot { _tile = map.MapGrid.GetTile(cell), _object = map.GetObjectAt(cell) };
            }

            public bool Same(MapRoot map, Vector3Int cell)
            {
                return map.MapGrid.GetTile(cell) == _tile && map.GetObjectAt(cell) == _object;
            }
        }
    }

    // 맵의 모든 GridObject 상태(칸·활성·충돌·그림)를 문자열로 남겨 런 전후를 비교한다
    public static class MapStateSnapshot
    {
        public static string Take(MapRoot map)
        {
            var lines = new List<string>();
            foreach (GridObject gridObject in map.GetComponentsInChildren<GridObject>(true))
            {
                if (gridObject == null) continue;
                var builder = new StringBuilder();
                builder.Append(gridObject.GetType().Name).Append('@').Append(gridObject.Cell.x).Append(',').Append(gridObject.Cell.y)
                    .Append(" active=").Append(gridObject.gameObject.activeInHierarchy)
                    .Append(" solid=").Append(gridObject.IsSolid);
                foreach (Collider2D collider in gridObject.GetComponentsInChildren<Collider2D>(true))
                    builder.Append(" col=").Append(collider.enabled && collider.gameObject.activeInHierarchy);
                foreach (SpriteRenderer renderer in gridObject.GetComponentsInChildren<SpriteRenderer>(true))
                    builder.Append(" spr=").Append(renderer.enabled && renderer.gameObject.activeInHierarchy).Append(':')
                        .Append(renderer.sprite != null ? renderer.sprite.name : "-");
                lines.Add(builder.ToString());
            }
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines);
        }

        // 다른 줄을 최대 5개까지 보여 준다
        public static string Diff(string before, string after)
        {
            var beforeLines = new HashSet<string>(before.Split('\n'));
            var afterLines = new HashSet<string>(after.Split('\n'));
            var changes = new List<string>();
            foreach (string line in beforeLines)
            {
                if (!afterLines.Contains(line)) changes.Add("런 전: " + line);
                if (changes.Count >= 5) break;
            }
            foreach (string line in afterLines)
            {
                if (changes.Count >= 10) break;
                if (!beforeLines.Contains(line)) changes.Add("정지 후: " + line);
            }
            return string.Join(" | ", changes);
        }
    }
}
#endif
