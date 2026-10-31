// 역할: 마스터·효과음·배경음 볼륨 슬라이더 3개와 값 표시를 담당.
// InGame의 PauseView와 Title의 SettingsView가 함께 쓰는 공용 부품. GameManager에 값을 넘기는 일은 각 씬의 Controller가 맡는다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 볼륨 3종 슬라이더 View
    public class VolumeSettingsView : MonoBehaviour
    {
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Slider _bgmSlider;
        [SerializeField] private TMP_Text _masterValue;
        [SerializeField] private TMP_Text _sfxValue;
        [SerializeField] private TMP_Text _bgmValue;

        public event Action<float> MasterVolumeChanged;
        public event Action<float> SfxVolumeChanged;
        public event Action<float> BgmVolumeChanged;

        // 슬라이더 리스너 연결
        private void Awake()
        {
            _masterSlider.onValueChanged.AddListener(value => HandleChanged(value, _masterValue, MasterVolumeChanged));
            _sfxSlider.onValueChanged.AddListener(value => HandleChanged(value, _sfxValue, SfxVolumeChanged));
            _bgmSlider.onValueChanged.AddListener(value => HandleChanged(value, _bgmValue, BgmVolumeChanged));
        }

        // 슬라이더와 값 표시에 현재 볼륨을 반영한다 (값 표시만 하고 변경 이벤트는 내지 않는다)
        public void SetVolumes(float master, float sfx, float bgm)
        {
            _masterSlider.SetValueWithoutNotify(master);
            _sfxSlider.SetValueWithoutNotify(sfx);
            _bgmSlider.SetValueWithoutNotify(bgm);
            SetValueLabel(_masterValue, master);
            SetValueLabel(_sfxValue, sfx);
            SetValueLabel(_bgmValue, bgm);
        }

        // 값 표시를 갱신하고 변경을 알린다
        private static void HandleChanged(float value, TMP_Text label, Action<float> changed)
        {
            SetValueLabel(label, value);
            changed?.Invoke(value);
        }

        // 0~1 값을 "50%" 형식으로 표시한다 (표시 칸이 없으면 건너뜀)
        private static void SetValueLabel(TMP_Text label, float value)
        {
            if (label != null) label.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }
    }
}