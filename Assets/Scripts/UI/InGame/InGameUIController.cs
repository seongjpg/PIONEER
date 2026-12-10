// 역할: InGame 씬의 모든 View 입력을 InGameManager·PlacementController에 전달하고 상태를 화면에 반영한다.
// 의존: InGameManager, MapLoader, PlacementController, InGameInputRouter, 각 View, MapRoot·PlacementInventory·PlaceableTile(Objects), GameManager
// 비고: InGame 씬의 유일한 UI Controller다. 볼륨 값은 PauseView 안의 VolumeSettingsView에서 받아 GameManager에 넘긴다.
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // InGame 씬 단일 UI Controller
    public class InGameUIController : MonoBehaviour
    {
        [SerializeField] private InGameManager _inGameManager;
        [SerializeField] private MapLoader _mapLoader;
        [SerializeField] private PlacementController _placementController;
        [SerializeField] private InGameInputRouter _inputRouter;
        [SerializeField] private HudView _hudView;
        [SerializeField] private ObjectListView _objectListView;
        [SerializeField] private RunPanelView _runPanelView;
        [SerializeField] private PauseView _pauseView;
        [SerializeField] private ClearView _clearView;
        [SerializeField] private PlacementPreviewView _placementPreview;
        [SerializeField] private SelectionActionView _selectionActionView;

        private PlacementInventory _inventory;
        // 지금 맵의 모델·테마로 찍은 서랍 아이콘과 배치 미리보기 (맵을 불러올 때마다 다시 찍는다)
        private readonly ModelIconCache _modelIcons = new ModelIconCache();
        // 공 방향 화살표 4개의 화면 모양 (매 프레임 다시 채운다)
        private readonly PlacementController.ArrowAnchor[] _arrowAnchors = new PlacementController.ArrowAnchor[4];

        // View·Manager·입력 이벤트 구독
        private void OnEnable()
        {
            // 컨트롤러와 삭제 아이콘이 서로 다른 프리팹에 있으면 인스펙터로 이을 수 없으므로 씬에서 찾는다
            if (_selectionActionView == null) _selectionActionView = FindObjectOfType<SelectionActionView>(true);

            _inGameManager.StateChanged += HandleStateChanged;
            _inGameManager.Cleared += HandleCleared;
            _mapLoader.MapLoaded += HandleMapLoaded;
            _placementController.SelectionChanged += HandleSelectionChanged;
            _inputRouter.ListDragStarted += HandleListDragStarted;
            _inputRouter.SetListHitTest(IsOverObjectSlot);

            _hudView.PauseClicked += HandlePauseClicked;
            _objectListView.ObjectSelected += HandleObjectSelected;
            _objectListView.ExpandedChanged += HandleListExpandedChanged;
            _runPanelView.RunClicked += HandleRunClicked;
            _runPanelView.StopClicked += HandleStopClicked;
            _runPanelView.ResetClicked += HandleResetClicked;
            if (_selectionActionView != null)
            {
                _selectionActionView.DeleteClicked += HandleDeleteClicked;
                _selectionActionView.RotateClicked += HandleRotateClicked;
                _selectionActionView.MoveDragStarted += HandleMoveDragStarted;
                _selectionActionView.MoveDragged += HandleMoveDragged;
                _selectionActionView.MoveDragEnded += HandleMoveDragEnded;
                _selectionActionView.MoveClicked += HandleMoveClicked;
                _selectionActionView.DirectionClicked += HandleDirectionClicked;
            }

            if (_pauseView != null)
            {
                _pauseView.ResumeClicked += HandleResumeClicked;
                _pauseView.ExitClicked += HandleExitClicked;
                _pauseView.Volume.MasterVolumeChanged += HandleMasterVolumeChanged;
                _pauseView.Volume.SfxVolumeChanged += HandleSfxVolumeChanged;
                _pauseView.Volume.BgmVolumeChanged += HandleBgmVolumeChanged;
            }

            if (_clearView != null)
            {
                _clearView.NextMapClicked += HandleNextMapClicked;
                _clearView.ExitToWorldClicked += HandleExitToWorldClicked;
            }
        }

        // View·Manager·입력 이벤트 구독 해제
        private void OnDisable()
        {
            _inGameManager.StateChanged -= HandleStateChanged;
            _inGameManager.Cleared -= HandleCleared;
            _mapLoader.MapLoaded -= HandleMapLoaded;
            _placementController.SelectionChanged -= HandleSelectionChanged;
            _inputRouter.ListDragStarted -= HandleListDragStarted;
            _inputRouter.SetListHitTest(null);

            _hudView.PauseClicked -= HandlePauseClicked;
            _objectListView.ObjectSelected -= HandleObjectSelected;
            _objectListView.ExpandedChanged -= HandleListExpandedChanged;
            _runPanelView.RunClicked -= HandleRunClicked;
            _runPanelView.StopClicked -= HandleStopClicked;
            _runPanelView.ResetClicked -= HandleResetClicked;
            if (_selectionActionView != null)
            {
                _selectionActionView.DeleteClicked -= HandleDeleteClicked;
                _selectionActionView.RotateClicked -= HandleRotateClicked;
                _selectionActionView.MoveDragStarted -= HandleMoveDragStarted;
                _selectionActionView.MoveDragged -= HandleMoveDragged;
                _selectionActionView.MoveDragEnded -= HandleMoveDragEnded;
                _selectionActionView.MoveClicked -= HandleMoveClicked;
                _selectionActionView.DirectionClicked -= HandleDirectionClicked;
            }

            if (_pauseView != null)
            {
                _pauseView.ResumeClicked -= HandleResumeClicked;
                _pauseView.ExitClicked -= HandleExitClicked;
                _pauseView.Volume.MasterVolumeChanged -= HandleMasterVolumeChanged;
                _pauseView.Volume.SfxVolumeChanged -= HandleSfxVolumeChanged;
                _pauseView.Volume.BgmVolumeChanged -= HandleBgmVolumeChanged;
            }

            if (_clearView != null)
            {
                _clearView.NextMapClicked -= HandleNextMapClicked;
                _clearView.ExitToWorldClicked -= HandleExitToWorldClicked;
            }

            if (_inventory != null) _inventory.CountChanged -= HandleInventoryChanged;
        }

        // 찍어 둔 아이콘 텍스처를 지운다
        private void OnDestroy()
        {
            _modelIcons.Clear();
        }

        // 시작할 때 창은 닫아 둔다
        private void Start()
        {
            if (_pauseView != null) _pauseView.SetVisible(false);
            if (_clearView != null) _clearView.Hide();
        }

        // 새 맵의 인벤토리를 구독하고 HUD·오브젝트 목록을 다시 그린다
        private void HandleMapLoaded(MapRoot map)
        {
            if (_inventory != null) _inventory.CountChanged -= HandleInventoryChanged;
            _inventory = map.Inventory;

            if (_inventory != null)
            {
                _inventory.CountChanged += HandleInventoryChanged;
                _objectListView.Build(_inventory.Slots);
                _modelIcons.Rebuild(map, _inventory.Slots, Camera.main);
                for (int i = 0; i < _inventory.Slots.Count; i++)
                {
                    PlaceableTile tile = _inventory.Slots[i].Tile;
                    if (tile == null) continue;
                    _objectListView.SetCount(tile, _inventory.GetRemaining(tile));
                    // 설치했을 때와 같은 모양·색으로 보이게 지금 맵에서 찍은 아이콘을 쓴다 (못 찍었으면 List Icon 그대로)
                    if (_modelIcons.TryGet(tile, out Sprite icon)) _objectListView.SetIcon(tile, icon);
                }
            }

            RefreshRemainingTotal();
            _hudView.SetMapLabel(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex);
            if (_placementPreview != null) _placementPreview.Build(map);
        }

        // 카메라 이동이 끝난 뒤 그리도록 LateUpdate에서 한다
        private void LateUpdate()
        {
            UpdateSelectionActions();
            UpdatePlacementPreview();
        }

        // 맵에서 고른 오브젝트 왼쪽에 삭제, 위에 이동, 회전할 수 있으면 오른쪽에 회전 아이콘을 띄운다
        // 맵에서 바로 끌어 옮기는 동안은 모두 숨기고, 이동 버튼으로 옮기는 동안은 옮겨 갈 칸을 따라간다
        private void UpdateSelectionActions()
        {
            if (_selectionActionView == null) return;

            bool draggingOnMap = _placementController.IsMovingSelection && !_placementController.IsMovingByHandle;
            if (!draggingOnMap
                && _placementController.TryGetSelectionAnchor(out Vector2 leftScreen)
                && _placementController.TryGetSelectionRightAnchor(out Vector2 rightScreen)
                && _placementController.TryGetSelectionTopAnchor(out Vector2 topScreen))
            {
                _selectionActionView.Show(leftScreen, rightScreen, topScreen,
                    _placementController.CanRotateSelected, _placementController.IsTapMoveArmed);
            }
            else
            {
                _selectionActionView.Hide();
            }

            // 편집 중에는 공 둘레에 지금 방향 화살표를 늘 띄우고, 공을 누르거나 탭했으면 4개 모두 띄운다
            // 커서(마우스, 누르고 있는 손가락)가 있는 영역의 방향을 미리 강조한다
            bool hasPointer = Input.touchCount > 0 || Input.mousePresent;
            Vector2 pointer = Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
            _placementController.UpdateDirectionHover(pointer, hasPointer);

            if (_placementController.TryGetBallArrowAnchors(_arrowAnchors))
            {
                _selectionActionView.ShowDirectionArrows(_arrowAnchors, _placementController.CurrentDirection,
                    _placementController.HoverDirection, _placementController.IsChoosingDirection);
            }
            else
            {
                _selectionActionView.HideDirectionArrows();
            }
        }

        // 배치 모드 표시 (명세 3.6): 배치 중에만 그리드, 손가락·커서 주변 원형 강조, 놓을 수 있는 칸에 미리보기
        // 맵에서 고른 오브젝트의 칸에는 테두리를 그린다
        private void UpdatePlacementPreview()
        {
            if (_placementPreview == null) return;

            _placementPreview.SetSelection(_placementController.SelectedCell);
            bool placing = _placementController.IsPlacing;
            _placementPreview.SetGridVisible(placing);
            if (!placing) return;

            // 이동 버튼(UI)을 끄는 중이면 그 위치를, 아니면 맵 입력 위치를 쓴다
            bool hasPointer = _placementController.TryGetSelectionMovePointer(out Vector2 screenPosition)
                || _inputRouter.TryGetPointer(out screenPosition);
            if (hasPointer
                && _placementController.TryGetPreviewTarget(screenPosition, out Vector3 world, out Vector3Int cell, out bool canPlace))
            {
                _placementPreview.SetPointer(world);
                PlaceableTile tile = _placementController.PreviewTile;
                if (_modelIcons.TryGet(tile, out Sprite modelIcon))
                {
                    // 지금 맵에서 찍은 모델 사진을 세워서 실제로 놓인 모델과 같게 보인다
                    _placementPreview.SetModelGhost(canPlace ? modelIcon : null, cell);
                }
                else
                {
                    Sprite sprite = tile == null ? null : tile.Sprite != null ? tile.Sprite : tile.ListIcon;
                    _placementPreview.SetGhost(canPlace ? sprite : null, cell);
                }
            }
            else
            {
                _placementPreview.ClearPointer();
            }
        }

        // 상태에 맞춰 실행 버튼·목록 활성 여부를 바꾸고, 편집 상태로 돌아오면 클리어 창을 닫는다
        private void HandleStateChanged(InGameState state)
        {
            bool canEdit = state.CanEditPlacement;
            _runPanelView.SetRunning(!canEdit);
            _runPanelView.SetEditInteractable(canEdit);
            _objectListView.SetInteractable(canEdit);
            if (canEdit && _clearView != null) _clearView.Hide();
        }

        // 클리어 창을 연다 (월드의 마지막 맵이면 다음 맵 버튼을 숨김)
        private void HandleCleared()
        {
            if (_clearView == null) return;
            string next = HudView.FormatStage(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex + 1);
            _clearView.Show(_mapLoader.HasNextMap(), next);
        }

        // 남은 수량을 목록에 반영한다. 선택 중인 오브젝트가 0개가 되면 선택을 푼다 (명세 3.5)
        private void HandleInventoryChanged(PlaceableTile tile, int remaining)
        {
            // 탭-탭 배치는 PlacementController가 직접 풀지만, 목록 드래그로 마지막 하나를 놓은 경우는 여기서 푼다
            if (remaining <= 0 && _placementController.SelectedTile == tile) _placementController.Select(tile);

            _objectListView.SetCount(tile, remaining);
            RefreshRemainingTotal();
        }

        // 남은 개수 합계를 토글 배지에 표시하고, 합계가 0(모두 배치)이면 런 버튼을 준비 상태로 바꾼다
        private void RefreshRemainingTotal()
        {
            int total = 0;
            if (_inventory != null)
            {
                // 같은 타일이 슬롯 두 칸에 들어 있어도 남은 수량은 타일 하나로 관리되므로 한 번만 센다
                HashSet<PlaceableTile> counted = new HashSet<PlaceableTile>();
                for (int i = 0; i < _inventory.Slots.Count; i++)
                {
                    PlaceableTile tile = _inventory.Slots[i].Tile;
                    if (tile != null && counted.Add(tile)) total += _inventory.GetRemaining(tile);
                }
            }

            _objectListView.SetTotal(total);
            _runPanelView.SetReady(total == 0);
        }

        // 선택 표시를 목록에 반영한다
        private void HandleSelectionChanged(PlaceableTile tile)
        {
            _objectListView.SetSelected(tile);
        }

        // 목록 슬롯 탭: 오브젝트 선택 (맵 선택은 PlacementController가 푼다)
        private void HandleObjectSelected(PlaceableTile tile)
        {
            _placementController.Select(tile);
        }

        // 목록 토글을 누르면 다른 기능을 쓴 것이므로 맵 선택을 푼다
        private void HandleListExpandedChanged(bool expanded)
        {
            _placementController.ClearPlacedSelection();
        }

        // 삭제 아이콘: 맵에서 고른 오브젝트를 걷는다
        private void HandleDeleteClicked()
        {
            _placementController.DeleteSelected();
        }

        // 회전 아이콘: 맵에서 고른 오브젝트를 한 단계 회전한다
        private void HandleRotateClicked()
        {
            _placementController.RotateSelected();
        }

        // 이동 아이콘 끌기 시작: 고른 오브젝트를 옮기는 중으로 둔다
        private void HandleMoveDragStarted(Vector2 screenPosition)
        {
            _placementController.BeginSelectionMove(screenPosition);
        }

        // 이동 아이콘 끄는 중: 미리보기 위치를 갱신한다
        private void HandleMoveDragged(Vector2 screenPosition)
        {
            _placementController.UpdateSelectionMove(screenPosition);
        }

        // 이동 아이콘 놓음: 맵 위면 그 칸으로 옮기고 선택을 유지하며, UI 위면 취소한다
        private void HandleMoveDragEnded(Vector2 screenPosition, bool canceled)
        {
            _placementController.EndSelectionMove(screenPosition, canceled);
        }

        // 이동 아이콘 탭: 탭 이동 모드를 켜거나 끈다 (다음 맵 탭 칸으로 옮기고 선택 유지)
        private void HandleMoveClicked()
        {
            _placementController.ToggleTapMove();
        }

        // 공 방향 화살표 탭: 그 방향으로 정한다
        private void HandleDirectionClicked(Vector2Int direction)
        {
            _placementController.SetBallDirection(direction);
        }

        // 입력 라우터의 목록 판정: 펼친 서랍의 슬롯 위일 때만 목록 드래그로 본다 (접힌 서랍의 빈자리는 맵 입력)
        private bool IsOverObjectSlot(Vector2 screenPosition)
        {
            return _objectListView.TryGetTileAt(screenPosition, out _);
        }

        // 리스트 드래그 시작: 해당 슬롯의 오브젝트로 드래그 시작
        private void HandleListDragStarted(Vector2 screenPosition)
        {
            if (_objectListView.TryGetTileAt(screenPosition, out PlaceableTile tile)) _placementController.BeginListDrag(tile);
        }

        // 실행 버튼 처리
        private void HandleRunClicked()
        {
            _inGameManager.Run();
        }

        // 정지 버튼 처리
        private void HandleStopClicked()
        {
            _inGameManager.Stop();
        }

        // 전체 초기화 버튼 처리
        private void HandleResetClicked()
        {
            _inGameManager.ResetPlacements();
        }

        // 일시정지 버튼 처리: 공·입력을 멈추고, pauseview의 volume 창에 현재 volume을 반영한 뒤 창을 연다
        private void HandlePauseClicked()
        {
            _placementController.ClearPlacedSelection();
            _inGameManager.SetPaused(true);
            _inputRouter.SetEnabled(false);
            if (_pauseView == null) return;

            var settings = GameManager.Instance?.Settings ?? AudioController.Current?.Settings;
            if (settings != null)
            {
                _pauseView.Volume.SetVolumes(settings.MasterVolume, settings.SfxVolume, settings.BgmVolume);
            }
            _pauseView.SetTitle($"Stage {HudView.FormatStage(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex)}");
            _pauseView.SetVisible(true);
        }

        // 재개 버튼 처리
        private void HandleResumeClicked()
        {
            SaveVolumeSettings();
            if (_pauseView != null) _pauseView.SetVisible(false);
            _inputRouter.SetEnabled(true);
            _inGameManager.SetPaused(false);
        }

        // 게임에서 나가기 버튼 처리
        private void HandleExitClicked()
        {
            SaveVolumeSettings();
            _inGameManager.ExitToMapSelect();
        }

        private static void SaveVolumeSettings()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.SavePendingSettings();
            else AudioController.Current?.SaveStandaloneSettings();
        }

        // 마스터 볼륨 변경 처리
        private void HandleMasterVolumeChanged(float volume)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.SetMasterVolume(volume);
            else AudioController.Current?.ChangeStandaloneSettings(settings => settings.MasterVolume = Mathf.Clamp01(volume));
        }

        // 효과음 볼륨 변경 처리
        private void HandleSfxVolumeChanged(float volume)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.SetSfxVolume(volume);
            else AudioController.Current?.ChangeStandaloneSettings(settings => settings.SfxVolume = Mathf.Clamp01(volume));
        }

        // 배경음 볼륨 변경 처리
        private void HandleBgmVolumeChanged(float volume)
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.SetBgmVolume(volume);
            else AudioController.Current?.ChangeStandaloneSettings(settings => settings.BgmVolume = Mathf.Clamp01(volume));
        }

        // 다음 맵으로 버튼 처리
        private void HandleNextMapClicked()
        {
            if (_clearView != null) _clearView.Hide();
            _inGameManager.GoToNextMap();
        }

        // 월드로 나가기 버튼 처리 (GameManager가 없는 현재는 창을 닫고 편집 상태로 돌아간다)
        private void HandleExitToWorldClicked()
        {
            if (GameManager.Instance != null)
            {
                _inGameManager.ExitToMapSelect();
                return;
            }

            Debug.Log("[InGame] GameManager가 없어 월드로 나갈 수 없어 편집 상태로 복귀");
            _inGameManager.Stop();
        }
    }
}
