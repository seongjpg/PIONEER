// 역할: 진척도는 progress.json, 설정은 PlayerPrefs에 저장하는 로컬 저장소다.
// 의존: ISaveRepository(인터페이스 구현체), SettingsData, ProgressData
// 비고: GameManager가 인스턴스를 만들어 ISaveRepository로 사용한다.
using System;
using System.IO;
using UnityEngine;

namespace Pioneer.Data
{
    // progress.json + PlayerPrefs 기반 로컬 저장소
    public class LocalSaveRepository : ISaveRepository
    {
        private const string MasterVolumeKey = "audio.masterVolume";
        private const string SfxVolumeKey = "audio.sfxVolume";
        private const string BgmVolumeKey = "audio.bgmVolume";
        private readonly string _progressFilePath;

        // 진척도 파일 경로를 받아 저장소를 만든다
        public LocalSaveRepository(string progressFilePath) => _progressFilePath = progressFilePath;

        // PlayerPrefs에서 설정을 불러온다
        public SettingsData LoadSettings()
        {
            var settings = SettingsData.CreateDefault();
            settings.MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, settings.MasterVolume));
            settings.SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, settings.SfxVolume));
            settings.BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, settings.BgmVolume));
            return settings;
        }

        // PlayerPrefs에 설정을 저장한다
        public void SaveSettings(SettingsData settings)
        {
            PlayerPrefs.SetFloat(MasterVolumeKey, settings.MasterVolume);
            PlayerPrefs.SetFloat(SfxVolumeKey, settings.SfxVolume);
            PlayerPrefs.SetFloat(BgmVolumeKey, settings.BgmVolume);
            PlayerPrefs.Save();
        }

        // progress.json에서 진척도를 불러온다
        public ProgressData LoadProgress()
        {
            try
            {
                var progress = JsonUtility.FromJson<ProgressData>(File.ReadAllText(_progressFilePath));
                if (progress != null && progress.HasMapList) return progress;
                Debug.LogWarning("클리어 기록의 맵 목록을 읽을 수 없습니다.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning($"클리어 기록을 불러오지 못했습니다: {error.Message}");
            }
            return new ProgressData();
        }

        // progress.json에 진척도를 저장한다
        public void SaveProgress(ProgressData progress)
        {
            string temporaryPath = _progressFilePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(progress, true));
            if (File.Exists(_progressFilePath))
                File.Replace(temporaryPath, _progressFilePath, null);
            else
                File.Move(temporaryPath, _progressFilePath);
        }
    }
}
