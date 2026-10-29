// 역할: 마스터·효과음·배경음 볼륨 값을 담는다.
// 직렬화 가능한 순수 클래스로, GameManager가 보관하고 저장소가 저장한다.

using System;
using UnityEngine;

namespace Pioneer.Data
{
    // 볼륨 3종 설정 값
    [Serializable]
    public class SettingsData
    {
        [SerializeField] private float _masterVolume;
        [SerializeField] private float _sfxVolume;
        [SerializeField] private float _bgmVolume;

        public float MasterVolume { get => _masterVolume; set => _masterVolume = value; }
        public float SfxVolume { get => _sfxVolume; set => _sfxVolume = value; }
        public float BgmVolume { get => _bgmVolume; set => _bgmVolume = value; }

        // 기본 볼륨 값으로 만든다. 0.5f가 기준
        public static SettingsData CreateDefault()
        {
            return new SettingsData { _masterVolume = 0.5f, _sfxVolume = 0.5f, _bgmVolume = 0.5f };
        }
    }
}