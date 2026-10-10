// 역할: 씬 전환 후에도 유지되며 설정·진척도·맵 데이터·오디오의 진입점이 된다.
// 의존: ISaveRepository·LocalSaveRepository·SettingsData·ProgressData(Data), MapContainer, AudioController
// 비고: 프로젝트 유일한 싱글톤이며 DontDestroyOnLoad로 유지된다.
using System;
using Pioneer.Data;
using UnityEngine;

namespace Pioneer.UI
{
    // 전역 진입점 싱글톤: 저장, 해금 판정, 선택 맵 전달, 씬 전환
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private MapContainer _mapContainer;
        [SerializeField] private AudioController _audioController;
        [SerializeField] private string _titleSceneName;
        [SerializeField] private string _inGameSceneName;

        private ISaveRepository _saveRepository;
        private SettingsData _settings;
        private ProgressData _progress;

        public static GameManager Instance { get; private set; }

        public MapContainer MapContainer => _mapContainer;
        public AudioController Audio => _audioController;
        public SettingsData Settings => _settings;
        public int SelectedWorld { get; private set; }
        public int SelectedMap { get; private set; }
        public int PendingMapSelectWorld { get; private set; }

        // 싱글톤 등록, 중복 파괴, 저장 데이터 로드
        private void Awake() { }

        // 해당 월드의 해금 여부를 반환한다
        public bool IsWorldUnlocked(int worldIndex) => throw new NotImplementedException();

        // 해당 맵의 해금 여부를 반환한다
        public bool IsMapUnlocked(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 해당 맵의 클리어 여부를 반환한다
        public bool IsMapCleared(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 해당 월드에서 클리어한 맵 개수를 반환한다
        public int GetClearedCount(int worldIndex) => throw new NotImplementedException();

        // 마스터 볼륨을 바꾸고 즉시 저장한다
        public void SetMasterVolume(float volume) => throw new NotImplementedException();

        // 효과음 볼륨을 바꾸고 즉시 저장한다
        public void SetSfxVolume(float volume) => throw new NotImplementedException();

        // 배경음 볼륨을 바꾸고 즉시 저장한다
        public void SetBgmVolume(float volume) => throw new NotImplementedException();

        // 선택 맵을 기록하고 InGame 씬을 불러온다
        public void StartMap(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // InGame 안에서 맵이 바뀌면 선택 맵을 갱신한다
        public void UpdateSelectedMap(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 클리어를 기록하고 즉시 저장한다
        public void ReportClear(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 해당 월드의 맵 선택 화면으로 Title 씬을 불러온다
        public void ReturnToMapSelect(int worldIndex) => throw new NotImplementedException();

        // Title 진입 후 맵 선택 복귀 요청을 비운다
        public void ConsumePendingMapSelect() => throw new NotImplementedException();

        // 게임을 종료한다
        public void QuitGame() => throw new NotImplementedException();

        // (월드, 맵) 쌍을 MapContainer에서 찾아 진척도 저장용 맵 ID로 바꾼다
        private string GetMapId(int worldIndex, int mapIndex) => throw new NotImplementedException();
    }
}
