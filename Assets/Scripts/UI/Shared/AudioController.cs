// 역할: 씬의 배경음과 공용 AudioMixer를 제어한다.
using System;
using System.IO;
using Pioneer.Data;
using UnityEngine;
using UnityEngine.Audio;

namespace Pioneer.UI
{
    public class AudioController : MonoBehaviour
    {
        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private AudioSource _bgmSource;
        [SerializeField] private AudioSource _sfxSource;
        [SerializeField] private bool _playOnStart;

        private AudioClip _defaultBgm;
        private AudioClip _requestedBgm;
        private LocalSaveRepository _standaloneRepository;
        private SettingsData _standaloneSettings;
        private bool _standaloneSettingsDirty;
        private bool _started;

        internal static AudioController Current { get; private set; }

        internal SettingsData Settings
        {
            get
            {
                if (GameManager.Instance != null) return GameManager.Instance.Settings;
                if (_standaloneSettings == null)
                {
                    _standaloneRepository = new LocalSaveRepository(
                        Path.Combine(Application.persistentDataPath, "progress.json"));
                    _standaloneSettings = _standaloneRepository.LoadSettings();
                }
                return _standaloneSettings;
            }
        }

        private void Awake()
        {
            if (_bgmSource == null) return;
            _defaultBgm = _bgmSource.clip;
            if (_playOnStart) _requestedBgm = _defaultBgm;
        }

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this) Current = null;
            SaveStandaloneSettings();
        }

        private void Start()
        {
            ApplyVolumes(Settings);
            _started = true;
            PlayBgm(_requestedBgm);
        }

        public void ApplyVolumes(SettingsData settings)
        {
            if (_mixer == null || settings == null) return;
            _mixer.SetFloat("MasterVolume", ToDecibel(settings.MasterVolume));
            _mixer.SetFloat("BgmVolume", ToDecibel(settings.BgmVolume));
            _mixer.SetFloat("SfxVolume", ToDecibel(settings.SfxVolume));
        }

        internal void PlayMapBgm(AudioClip clip) => PlayBgm(clip != null ? clip : _defaultBgm);

        public void PlayBgm(AudioClip clip)
        {
            _requestedBgm = clip;
            if (!_started || _bgmSource == null) return;
            if (clip == null)
            {
                _bgmSource.Stop();
                return;
            }

            if (_bgmSource.clip == clip && _bgmSource.isPlaying) return;

            _bgmSource.clip = clip;
            _bgmSource.loop = true;
            _bgmSource.Play();
        }

        public void StopBgm() => PlayBgm(null);

        public void PlaySfx(AudioClip clip)
        {
            if (_sfxSource != null && clip != null) _sfxSource.PlayOneShot(clip);
        }

        public void PlaySfx(AudioClip clip, AudioSource source)
        {
            if (clip == null || source == null) return;
            if (_sfxSource != null)
                source.outputAudioMixerGroup = _sfxSource.outputAudioMixerGroup;
            source.PlayOneShot(clip);
        }

        internal void ChangeStandaloneSettings(Action<SettingsData> change)
        {
            if (GameManager.Instance != null) return;
            SettingsData settings = Settings;
            change(settings);
            _standaloneSettingsDirty = true;
            ApplyVolumes(settings);
        }

        internal void SaveStandaloneSettings()
        {
            if (!_standaloneSettingsDirty) return;
            try
            {
                _standaloneRepository.SaveSettings(_standaloneSettings);
                _standaloneSettingsDirty = false;
            }
            catch (PlayerPrefsException error)
            {
                Debug.LogWarning($"볼륨 설정을 저장하지 못했습니다: {error.Message}");
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveStandaloneSettings();
        }

        private void OnApplicationQuit() => SaveStandaloneSettings();

        private static float ToDecibel(float volume) =>
            20f * Mathf.Log10(Mathf.Clamp(volume, 0.0001f, 1f));
    }
}
