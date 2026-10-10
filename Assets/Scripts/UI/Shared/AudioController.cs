// 역할: AudioMixer에 볼륨을 적용하고 BGM·효과음을 재생한다.
// 의존: SettingsData(Data), AudioMixer, AudioSource
// 비고: GameManager와 같은 오브젝트에 붙어 GameManager가 소유한다.
using System;
using Pioneer.Data;
using UnityEngine;
using UnityEngine.Audio;

namespace Pioneer.UI
{
    // 볼륨 적용과 BGM·효과음 재생
    public class AudioController : MonoBehaviour
    {
        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private AudioSource _bgmSource;
        [SerializeField] private AudioSource _sfxSource;
        [SerializeField] private string _masterParameter;
        [SerializeField] private string _sfxParameter;
        [SerializeField] private string _bgmParameter;

        // 설정 값 3종을 믹서에 적용한다
        public void ApplyVolumes(SettingsData settings) => throw new NotImplementedException();

        // BGM을 교체해 반복 재생한다
        public void PlayBgm(AudioClip clip) => throw new NotImplementedException();

        // BGM을 멈춘다
        public void StopBgm() => throw new NotImplementedException();

        // 효과음을 한 번 재생한다
        public void PlaySfx(AudioClip clip) => throw new NotImplementedException();

        // 0~1 볼륨을 믹서용 dB 값으로 바꾼다
        private static float ToDecibel(float volume) => throw new NotImplementedException();
    }
}
