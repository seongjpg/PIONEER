// 역할: 진척도는 progress.json, 설정은 PlayerPrefs에 저장하는 로컬 저장소다.
// 의존: ISaveRepository(인터페이스 구현체), SettingsData, ProgressData
// 비고: GameManager가 인스턴스를 만들어 ISaveRepository로 사용한다.
using System;

namespace Pioneer.Data
{
    // progress.json + PlayerPrefs 기반 로컬 저장소
    public class LocalSaveRepository : ISaveRepository
    {
        private readonly string _progressFilePath;

        // 진척도 파일 경로를 받아 저장소를 만든다
        public LocalSaveRepository(string progressFilePath) => throw new NotImplementedException();

        // PlayerPrefs에서 설정을 불러온다
        public SettingsData LoadSettings() { return new SettingsData(); }

        // PlayerPrefs에 설정을 저장한다
        public void SaveSettings(SettingsData settings) { }

        // progress.json에서 진척도를 불러온다
        public ProgressData LoadProgress() { return new ProgressData(); }

        // progress.json에 진척도를 저장한다
        public void SaveProgress(ProgressData progress) { }
    }
}
