// 역할: 씬 전환 후에도 유지되며 설정·진척도·맵 데이터, 오디오의 진입점이 되고, 해금 판정과 씬 전환 담당.
// 의존: ISaveRepository·LocalSaveRepository·SettingsData·ProgressData(Data), MapContainer, AudioController, SceneManager
// 비고: 씬 전환 후에도 유지되며 클리어 기록을 로컬 파일에 저장한다.
using System;
using System.IO;
using Pioneer.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pioneer.UI
{
    // 전역 진입점 싱글톤: 클리어 기록 저장, 해금 판정, 선택 맵 전달, 씬 전환
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private MapContainer _mapContainer;
        [SerializeField] private string _titleSceneName = "Title";
        [SerializeField] private string _inGameSceneName = "InGame";
        [SerializeField] private bool _unlockAllInEditor;

        private ISaveRepository _saveRepository;
        private SettingsData _settings;
        private ProgressData _progress;
        private bool _progressDirty;
        private bool _settingsDirty;

        public static GameManager Instance { get; private set; }

        public MapContainer MapContainer => _mapContainer;
        public AudioController Audio => AudioController.Current;
        public SettingsData Settings => _settings;
        public int SelectedWorld { get; private set; }
        public int SelectedMap { get; private set; }
        public int PendingMapSelectWorld { get; private set; }
        public bool HasPendingMapSelect { get; private set; }

        // 에디터에서 맵 전체 해금 상태를 켰는지 반환한다 (빌드에서는 항상 false)
        private bool UnlockAll
        {
            get
            {
#if UNITY_EDITOR
                return _unlockAllInEditor;
#else
                return false;
#endif
            }
        }

        // 싱글톤 등록, 중복 파괴, 설정·진척도 초기화
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            _saveRepository = new LocalSaveRepository(Path.Combine(Application.persistentDataPath, "progress.json"));
            _settings = _saveRepository.LoadSettings();
            _progress = _saveRepository.LoadProgress();
        }

        // 파괴될 때 싱글톤 등록을 해제한다
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // 해당 월드의 해금 여부를 반환한다 (첫 월드는 항상, 이후는 이전 월드를 모두 클리어해야 열림)
        public bool IsWorldUnlocked(int worldIndex)
        {
            if (UnlockAll || worldIndex == 0) return true;
            if (_mapContainer == null || worldIndex < 0 || worldIndex >= _mapContainer.WorldCount) return false;

            int previous = worldIndex - 1;
            int mapCount = _mapContainer.GetMapCount(previous);
            return mapCount > 0 && GetClearedCount(previous) >= mapCount;
        }

        // 해당 맵의 해금 여부를 반환한다 (월드가 열려 있고, 첫 맵이거나 이전 맵을 클리어해야 열림)
        public bool IsMapUnlocked(int worldIndex, int mapIndex)
        {
            if (UnlockAll) return true;
            if (!IsWorldUnlocked(worldIndex)) return false;
            if (mapIndex == 0) return true;
            return IsMapCleared(worldIndex, mapIndex - 1) || IsMapCleared(worldIndex, mapIndex);
        }

        // 해당 맵의 클리어 여부를 반환한다
        public bool IsMapCleared(int worldIndex, int mapIndex)
        {
            string mapId = GetMapId(worldIndex, mapIndex);
            return mapId != null && _progress.IsCleared(mapId);
        }

        // 해당 월드에서 클리어한 맵 개수를 반환한다
        public int GetClearedCount(int worldIndex)
        {
            if (_mapContainer == null) return 0;

            int count = 0;
            int mapCount = _mapContainer.GetMapCount(worldIndex);
            for (int i = 0; i < mapCount; i++)
            {
                if (IsMapCleared(worldIndex, i)) count++;
            }
            return count;
        }

        // 마스터 볼륨 설정값을 바꾼다
        public void SetMasterVolume(float volume)
        {
            _settings.MasterVolume = Mathf.Clamp01(volume);
            ApplyVolumeChange();
        }

        // 효과음 볼륨 설정값을 바꾼다
        public void SetSfxVolume(float volume)
        {
            _settings.SfxVolume = Mathf.Clamp01(volume);
            ApplyVolumeChange();
        }

        // 배경음 볼륨 설정값을 바꾼다
        public void SetBgmVolume(float volume)
        {
            _settings.BgmVolume = Mathf.Clamp01(volume);
            ApplyVolumeChange();
        }

        private void ApplyVolumeChange()
        {
            _settingsDirty = true;
            Audio?.ApplyVolumes(_settings);
        }

        public void SavePendingSettings()
        {
            if (!_settingsDirty) return;
            try
            {
                _saveRepository.SaveSettings(_settings);
                _settingsDirty = false;
            }
            catch (PlayerPrefsException error)
            {
                Debug.LogWarning($"볼륨 설정을 저장하지 못했습니다: {error.Message}");
            }
        }

        // 선택 맵을 기록하고 InGame 씬을 불러온다
        public void StartMap(int worldIndex, int mapIndex)
        {
            SelectedWorld = worldIndex;
            SelectedMap = mapIndex;
            RecordLastPlayed(worldIndex, mapIndex);
            SceneManager.LoadScene(_inGameSceneName);
        }

        // InGame 안에서 맵이 바뀌면 선택 맵을 갱신한다
        public void UpdateSelectedMap(int worldIndex, int mapIndex)
        {
            SelectedWorld = worldIndex;
            SelectedMap = mapIndex;
            RecordLastPlayed(worldIndex, mapIndex);
        }

        // 마지막으로 플레이한 맵의 월드 번호를 반환한다 (기록이 없거나 그 맵이 없어졌으면 -1)
        public int GetLastPlayedWorld()
        {
            string mapId = _progress.LastPlayedMapId;
            if (_mapContainer == null || string.IsNullOrEmpty(mapId)) return -1;

            for (int world = 0; world < _mapContainer.WorldCount; world++)
            {
                int mapCount = _mapContainer.GetMapCount(world);
                for (int map = 0; map < mapCount; map++)
                {
                    if (GetMapId(world, map) == mapId) return world;
                }
            }
            return -1;
        }

        // 마지막으로 플레이한 맵을 저장한다 (맵 순서가 바뀌어도 유지되도록 맵 ID로)
        private void RecordLastPlayed(int worldIndex, int mapIndex)
        {
            if (!_progress.SetLastPlayed(GetMapId(worldIndex, mapIndex))) return;
            _progressDirty = true;
            SavePendingProgress();
        }

        // 클리어를 기록한다
        public void ReportClear(int worldIndex, int mapIndex)
        {
            string mapId = GetMapId(worldIndex, mapIndex);
            if (mapId == null) return;
            if (!_progress.IsCleared(mapId))
            {
                _progress.MarkCleared(mapId);
                _progressDirty = true;
            }
            SavePendingProgress();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            SavePendingSettings();
            SavePendingProgress();
        }

        private void OnApplicationQuit()
        {
            SavePendingSettings();
            SavePendingProgress();
        }

        private void SavePendingProgress()
        {
            if (!_progressDirty) return;
            try
            {
                _saveRepository.SaveProgress(_progress);
                _progressDirty = false;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"클리어 기록 저장을 다시 시도할 예정입니다: {error.Message}");
            }
        }

        // 해당 월드의 맵 선택 화면으로 돌아가도록 기록하고 Title 씬을 불러온다
        public void ReturnToMapSelect(int worldIndex)
        {
            PendingMapSelectWorld = worldIndex;
            HasPendingMapSelect = true;
            SceneManager.LoadScene(_titleSceneName);
        }

        // Title 진입 후 맵 선택 복귀 요청을 비운다
        public void ConsumePendingMapSelect()
        {
            HasPendingMapSelect = false;
        }

        // 게임을 종료한다. 에디터에서는 플레이 모드를 끈다.
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // (월드, 맵) 쌍을 MapContainer에서 찾아 진척도 저장용 맵 ID로 바꾼다. 없으면 null을 반환.
        private string GetMapId(int worldIndex, int mapIndex)
        {
            if (_mapContainer == null || !_mapContainer.TryGetEntry(worldIndex, mapIndex, out MapEntry entry)) return null;
            return string.IsNullOrEmpty(entry.MapId) ? null : entry.MapId; 
        }
    }
}
