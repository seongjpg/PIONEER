// 역할: Title 씬의 모든 View 입력을 받아 TitleModel을 갱신하고 화면을 전환한다.
// 의존: TitleModel, TitleView, SettingsView(VolumeSettingsView), WorldSelectView, MapSelectView, GameManager
// 비고: Title 씬의 유일한 Controller다. GameManager의 Awake가 먼저 끝나도록 모델은 Start에서 만든다.
//       월드 선택은 시작하기로 들어오면 마지막으로 플레이한 월드, 맵 선택에서 돌아오면 들어갔던 월드를 보여 준다.
//       전환(명세 6장): 월드 → 맵은 공 퇴장 후 맵 선택 페이드 인, 맵 → 월드는 맵 선택 페이드 아웃, 인게임 → 맵 선택은 바로 표시.
//       맵 선택 화면은 월드 선택 화면보다 위(뒤 형제)에 있어야 페이드가 보인다.
//       타이틀 → 월드 선택은 원형 전환(IrisTransitionView)으로 넘어간다. 비어 있으면 바로 바꾼다.
//       뒤로가기 키(안드로이드, 에디터는 Esc): 설정 창 닫기 > 맵 선택 → 월드 선택 → 타이틀 → 게임 종료. 전환 중에는 무시한다.
using Pioneer.Data;
using UnityEngine;

namespace Pioneer.UI
{
    // Title 씬 단일 Controller
    public class TitleUIController : MonoBehaviour
    {
        // 지금 보이는 화면 (뒤로가기 키 처리용)
        private enum TitleScreen
        {
            Title,
            WorldSelect,
            MapSelect,
        }

        [SerializeField] private TitleView _titleView;
        [SerializeField] private SettingsView _settingsView;
        [SerializeField] private WorldSelectView _worldSelectView;
        [SerializeField] private MapSelectView _mapSelectView;
        [SerializeField] private IrisTransitionView _iris;

        private TitleModel _model;
        private GameManager _gameManager;
        private TitleScreen _screen;
        private bool _settingsOpen;

        // View 이벤트 구독
        private void OnEnable()
        {
            _titleView.StartClicked += HandleStartClicked;
            _settingsView.CloseClicked += HandleSettingsClosed;
            _settingsView.Volume.MasterVolumeChanged += HandleMasterVolumeChanged;
            _settingsView.Volume.SfxVolumeChanged += HandleSfxVolumeChanged;
            _settingsView.Volume.BgmVolumeChanged += HandleBgmVolumeChanged;
            _worldSelectView.WorldSelected += HandleWorldSelected;
            _worldSelectView.BackClicked += HandleBackToTitle;
            _worldSelectView.SettingsClicked += HandleSettingsClicked;
            _mapSelectView.MapSelected += HandleMapSelected;
            _mapSelectView.BackClicked += HandleBackToWorld;
        }

        // View 이벤트 구독 해제
        private void OnDisable()
        {
            _titleView.StartClicked -= HandleStartClicked;
            _settingsView.CloseClicked -= HandleSettingsClosed;
            _settingsView.Volume.MasterVolumeChanged -= HandleMasterVolumeChanged;
            _settingsView.Volume.SfxVolumeChanged -= HandleSfxVolumeChanged;
            _settingsView.Volume.BgmVolumeChanged -= HandleBgmVolumeChanged;
            _worldSelectView.WorldSelected -= HandleWorldSelected;
            _worldSelectView.BackClicked -= HandleBackToTitle;
            _worldSelectView.SettingsClicked -= HandleSettingsClicked;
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

        // 뒤로가기 키 처리
        private void Update()
        {
            if (_model == null || !Input.GetKeyDown(KeyCode.Escape)) return;
            if (_iris != null && _iris.IsPlaying) return;

            if (_settingsOpen) HandleSettingsClosed();
            else if (_screen == TitleScreen.MapSelect) HandleBackToWorld();
            else if (_screen == TitleScreen.WorldSelect) HandleBackToTitle();
            else HandleQuitClicked();
        }

        // 타이틀 화면만 표시한다
        private void ShowTitle()
        {
            _screen = TitleScreen.Title;
            _titleView.SetVisible(true);
            _worldSelectView.SetVisible(false);
            _mapSelectView.SetVisible(false);
        }

        // 월드 선택 화면을 갱신해 해당 월드 카드로 표시한다
        private void ShowWorldSelect(int worldIndex)
        {
            _screen = TitleScreen.WorldSelect;
            RefreshWorldSelect(worldIndex);
            _titleView.SetVisible(false);
            _worldSelectView.SetVisible(true);
            _mapSelectView.SetVisible(false);
        }

        // 월드 카드 내용을 채우고 해당 월드 카드를 가운데에 둔다
        private void RefreshWorldSelect(int worldIndex)
        {
            int worldCount = _model.GetWorldCount();
            _worldSelectView.BuildCards(worldCount);
            for (int i = 0; i < worldCount; i++)
            {
                _worldSelectView.SetCard(i, _model.GetWorldNumber(i), _model.IsWorldUnlocked(i));
            }
            _worldSelectView.ShowWorld(worldIndex);
        }

        // 해당 월드의 맵 선택 화면을 바로 표시한다 (인게임에서 돌아올 때)
        private void ShowMapSelect(int worldIndex)
        {
            _screen = TitleScreen.MapSelect;
            RefreshMapSelect(worldIndex);
            _titleView.SetVisible(false);
            _worldSelectView.SetVisible(false);
            _mapSelectView.SetVisible(true);
        }

        // 맵 선택 화면의 월드 카드와 타일을 해당 월드로 채운다
        private void RefreshMapSelect(int worldIndex)
        {
            _model.SelectWorld(worldIndex);

            int mapCount = _model.GetMapCount(worldIndex);
            _mapSelectView.SetWorld(_model.GetWorldNumber(worldIndex));
            _mapSelectView.BuildTiles(mapCount);
            for (int i = 0; i < mapCount; i++)
            {
                _mapSelectView.SetTile(i, _model.IsMapCleared(worldIndex, i), _model.IsMapUnlocked(worldIndex, i));
            }
        }

        // 타이틀 탭 처리: 원형 전환으로 화면을 덮은 뒤 마지막으로 플레이한 월드를 보여 준다
        private void HandleStartClicked()
        {
            if (_model == null) return;
            int world = _model.GetInitialWorld();
            if (_iris == null || !_iris.Play(() => ShowWorldSelect(world))) ShowWorldSelect(world);
        }

        // 설정 열기 처리 (월드 선택의 톱니 버튼): 현재 볼륨을 표시하고 창을 연다
        private void HandleSettingsClicked()
        {
            SettingsData settings = _gameManager.Settings;
            if (settings != null) _settingsView.Volume.SetVolumes(settings.MasterVolume, settings.SfxVolume, settings.BgmVolume);
            _settingsView.SetVisible(true);
            _settingsOpen = true;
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
            _settingsOpen = false;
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

        // 월드 카드 선택 처리 (잠긴 월드는 무시). 공이 나간 뒤 불리며, 맵 선택이 위에서 나타난 다음 월드 선택을 숨긴다 (명세 4.5)
        private void HandleWorldSelected(int worldIndex)
        {
            if (!_model.IsWorldUnlocked(worldIndex)) return;
            _screen = TitleScreen.MapSelect;
            RefreshMapSelect(worldIndex);
            _mapSelectView.FadeIn(() => _worldSelectView.SetVisible(false));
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

        // 월드 선택으로 돌아가기 처리: 들어갔던 월드를 아래에 깔고 맵 선택을 페이드로 걷어 낸다 (명세 4.6, 5.4)
        private void HandleBackToWorld()
        {
            int world = _model.SelectedWorld >= 0 ? _model.SelectedWorld : _model.GetInitialWorld();
            _screen = TitleScreen.WorldSelect;
            RefreshWorldSelect(world);
            _titleView.SetVisible(false);
            _worldSelectView.SetVisible(true);
            _mapSelectView.FadeOut();
        }
    }
}
