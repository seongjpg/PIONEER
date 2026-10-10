// 역할: 설정과 진척도를 불러오고 저장하는 저장소의 계약을 정의한다.
// 의존: SettingsData, ProgressData
// 구현은 LocalSaveRepository, 사용은 GameManager만 하며, 저장 방식 교체 시 구현체만 바꾼다.

namespace Pioneer.Data
{
    // 설정·진척도 로드/저장 계약
    public interface ISaveRepository
    {
        // 저장된 설정을 불러온다
        SettingsData LoadSettings();

        // 설정을 저장한다
        void SaveSettings(SettingsData settings);

        // 저장된 진척도를 불러온다
        ProgressData LoadProgress();

        // 진척도를 저장한다
        void SaveProgress(ProgressData progress);
    }
}
