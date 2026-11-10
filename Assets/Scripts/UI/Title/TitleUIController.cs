// 역할: Title 씬의 모든 View 입력을 받아 TitleModel을 갱신하고 화면을 전환한다.
// 의존: TitleModel, TitleView, SettingsView(VolumeSettingsView), WorldSelectView, MapSelectView, GameManager
// 비고: Title 씬의 유일한 Controller다. GameManager의 Awake가 먼저 끝나도록 모델은 Start에서 만든다.
using Pioneer.Data;
using UnityEngine;

namespace Pioneer.UI
{
    // Title 씬 단일 Controller
    public class TitleUIController : MonoBehaviour
    {
        [SerializeField] private TitleView _titleView;
        [SerializeField] private SettingsView _settingsView;
        [SerializeField] private WorldSelectView _worldSelectView;
        [SerializeField] private MapSelectView _mapSelectView;

        private TitleModel _model;
        private GameManager _gameManager;

        // View 이벤트 구독
        private void OnEnable()
        {
            _titleView.StartClicked += HandleStartClicked;
            _titleView.SettingsClicked += HandleSettingsClicked;
            _titleView.QuitClicked += HandleQuitClicked;
            _settingsView.CloseClicked += HandleSettingsClosed;
            _settingsView.Volume.MasterVolumeChanged += HandleMasterVolumeChanged;
            _settingsView.Volume.SfxVolumeChanged += HandleSfxVolumeChanged;
            _settingsView.Volume.BgmVolumeChanged += HandleBgmVolumeChanged;
            _worldSelectView.WorldSelected += HandleWorldSelected;
            _worldSelectView.BackClicked += HandleBackToTitle;
            _mapSelectView.MapSelected += HandleMapSelected;
            _mapSelectView.BackClicked += HandleBackToWorld;
        }

        // View 이벤트 구독 해제
        private void OnDisable()
        {
            _titleView.StartClicked -= HandleStartClicked;
            _titleView.SettingsClicked -= HandleSettingsClicked;
            _titleView.QuitClicked -= HandleQuitClicked;
            _settingsView.CloseClicked -= HandleSettingsClosed;
            _settingsView.Volume.MasterVolumeChanged -= HandleMasterVolumeChanged;
            _settingsView.Volume.SfxVolumeChanged -= HandleSfxVolumeChanged;
            _settingsView.Volume.BgmVolumeChanged -= HandleBgmVolumeChanged;
            _worldSelectView.WorldSelected -= HandleWorldSelected;
            _worldSelectView.BackClicked -= HandleBackToTitle;
            _mapSelectView.MapSelected -= HandleMapSelected;
            _mapSelectView.BackClicked -= HandleBackToWorld;
        }

        // 모델을 만들고, 맵 선택 복귀 요청이 있으면 해당 월드 맵 선택을, 없으면 타이틀을 띄운다
        private void Start()
        {
            _gameManager = GameManager.Instance;
            if (_gameManager == null)
            {
                Debug.LogError("[Title] GameManager가 없습니다. Title 씬에 GameManager 오브젝트를 두세요.");
                return;
            }

            _model = new TitleModel(_gameManager);
            _settingsView.SetVisible(false);

            if (_gameManager.HasPendingMapSelect)
            {
                int world = _gameManager.PendingMapSelectWorld;
                _gameManager.ConsumePendingMapSelect();
                ShowMapSelect(world);
            }
            else
            {
                ShowTitle();
            }
        }

        // 타이틀 화면만 표시한다
        private void ShowTitle()
        {
            _titleView.SetVisible(true);
            _worldSelectView.SetVisible(false);
            _mapSelectView.SetVisible(false);
        }

        // 월드 선택 화면을 갱신해 표시한다
        private void ShowWorldSelect()
        {
            int worldCount = _model.GetWorldCount();
            _worldSelectView.BuildCards(worldCount);
            for (int i = 0; i < worldCount; i++)
            {
                _worldSelectView.SetCard(i, _model.GetWorldName(i), _model.GetClearedCount(i), _model.GetMapCount(i), _model.IsWorldUnlocked(i));
            }

            _titleView.SetVisible(false);
            _worldSelectView.SetVisible(true);
            _mapSelectView.SetVisible(false);
        }

        // 해당 월드의 맵 선택 화면을 갱신해 표시한다
        private void ShowMapSelect(int worldIndex)
        {
            _model.SelectWorld(worldIndex);

            int mapCount = _model.GetMapCount(worldIndex);
            _mapSelectView.SetHeader(_model.GetWorldName(worldIndex), _model.GetClearedCount(worldIndex), mapCount);
            _mapSelectView.BuildTiles(worldIndex, mapCount);
            for (int i = 0; i < mapCount; i++)
            {
                _mapSelectView.SetTile(i, _model.IsMapCleared(worldIndex, i), _model.IsMapUnlocked(worldIndex, i));
            }

            _titleView.SetVisible(false);
            _worldSelectView.SetVisible(false);
            _mapSelectView.SetVisible(true);
        }

        // 시작하기 버튼 처리
        private void HandleStartClicked()
        {
            ShowWorldSelect();
        }

        // 설정 열기 처리: 현재 볼륨을 표시하고 창을 연다
        private void HandleSettingsClicked()
        {
            SettingsData settings = _gameManager.Settings;
            if (settings != null) _settingsView.Volume.SetVolumes(settings.MasterVolume, settings.SfxVolume, settings.BgmVolume);
            _settingsView.SetVisible(true);
        }

        // 게임 종료 처리
        private void HandleQuitClicked()
        {
            _gameManager.QuitGame();
        }

        // 설정 닫기 처리
        private void HandleSettingsClosed()
        {
            _gameManager.SavePendingSettings();
            _settingsView.SetVisible(false);
        }

        // 마스터 볼륨 변경 처리
        private void HandleMasterVolumeChanged(float volume)
        {
            _gameManager.SetMasterVolume(volume);
        }

        // 효과음 볼륨 변경 처리
        private void HandleSfxVolumeChanged(float volume)
        {
            _gameManager.SetSfxVolume(volume);
        }

        // 배경음 볼륨 변경 처리
        private void HandleBgmVolumeChanged(float volume)
        {
            _gameManager.SetBgmVolume(volume);
        }

        // 월드 카드 선택 처리 (잠긴 월드는 무시)
        private void HandleWorldSelected(int worldIndex)
        {
            if (_model.IsWorldUnlocked(worldIndex)) ShowMapSelect(worldIndex);
        }

        // 타이틀로 돌아가기 처리
        private void HandleBackToTitle()
        {
            _model.ClearSelection();
            ShowTitle();
        }

        // 맵 타일 선택 처리 (잠긴 맵은 무시)
        private void HandleMapSelected(int mapIndex)
        {
            int world = _model.SelectedWorld;
            if (_model.IsMapUnlocked(world, mapIndex)) _gameManager.StartMap(world, mapIndex);
        }

        // 월드 선택으로 돌아가기 처리
        private void HandleBackToWorld()
        {
            ShowWorldSelect();
        }
    }
}
