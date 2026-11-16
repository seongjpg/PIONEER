// 역할: InGame 씬의 모든 View 입력을 InGameManager·PlacementController에 전달하고 상태를 화면에 반영한다.
// 의존: InGameManager, MapLoader, PlacementController, InGameInputRouter, 각 View, MapRoot·PlacementInventory·PlaceableTile(Objects), GameManager
// 비고: InGame 씬의 유일한 UI Controller다. 볼륨 값은 PauseView 안의 VolumeSettingsView에서 받아 GameManager에 넘긴다.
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

        private PlacementInventory _inventory;

        // View·Manager·입력 이벤트 구독
        private void OnEnable()
        {
            _inGameManager.StateChanged += HandleStateChanged;
            _inGameManager.Cleared += HandleCleared;
            _mapLoader.MapLoaded += HandleMapLoaded;
            _placementController.SelectionChanged += HandleSelectionChanged;
            _inputRouter.ListDragStarted += HandleListDragStarted;

            _hudView.PauseClicked += HandlePauseClicked;
            _objectListView.ObjectSelected += HandleObjectSelected;
            _runPanelView.RunClicked += HandleRunClicked;
            _runPanelView.StopClicked += HandleStopClicked;
            _runPanelView.ResetClicked += HandleResetClicked;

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

            _hudView.PauseClicked -= HandlePauseClicked;
            _objectListView.ObjectSelected -= HandleObjectSelected;
            _runPanelView.RunClicked -= HandleRunClicked;
            _runPanelView.StopClicked -= HandleStopClicked;
            _runPanelView.ResetClicked -= HandleResetClicked;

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
                for (int i = 0; i < _inventory.Slots.Count; i++)
                {
                    PlaceableTile tile = _inventory.Slots[i].Tile;
                    if (tile != null) _objectListView.SetCount(tile, _inventory.GetRemaining(tile));
                }
            }

            _hudView.SetMapLabel(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex);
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
            if (_clearView != null) _clearView.Show(_mapLoader.HasNextMap());
        }

        // 남은 수량을 목록에 반영한다
        private void HandleInventoryChanged(PlaceableTile tile, int remaining)
        {
            _objectListView.SetCount(tile, remaining);
        }

        // 선택 표시를 목록에 반영한다
        private void HandleSelectionChanged(PlaceableTile tile)
        {
            _objectListView.SetSelected(tile);
        }

        // 목록 슬롯 탭: 오브젝트 선택
        private void HandleObjectSelected(PlaceableTile tile)
        {
            _placementController.Select(tile);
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
            _inGameManager.SetPaused(true);
            _inputRouter.SetEnabled(false);
            if (_pauseView == null) return;

            var settings = GameManager.Instance?.Settings ?? AudioController.Current?.Settings;
            if (settings != null)
            {
                _pauseView.Volume.SetVolumes(settings.MasterVolume, settings.SfxVolume, settings.BgmVolume);
            }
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
