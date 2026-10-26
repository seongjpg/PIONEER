// 역할: 일시정지 창의 볼륨 슬라이더, 게임에서 나가기, 재개 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 로직 없이 표시와 입력 전달만 한다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 일시정지 창 View
    public class PauseView : MonoBehaviour
    {
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Slider _bgmSlider;
        [SerializeField] private Button _exitButton;
        [SerializeField] private Button _resumeButton;

        public event Action<float> MasterVolumeChanged;
        public event Action<float> SfxVolumeChanged;
        public event Action<float> BgmVolumeChanged;
        public event Action ExitClicked;
        public event Action ResumeClicked;

        // 슬라이더·버튼 리스너 연결
        private void Awake()
        {
            _masterSlider.onValueChanged.AddListener(value => MasterVolumeChanged?.Invoke(value));
            _sfxSlider.onValueChanged.AddListener(value => SfxVolumeChanged?.Invoke(value));
            _bgmSlider.onValueChanged.AddListener(value => BgmVolumeChanged?.Invoke(value));
            _exitButton.onClick.AddListener(() => ExitClicked?.Invoke());
            _resumeButton.onClick.AddListener(() => ResumeClicked?.Invoke());
        }

        // 슬라이더에 현재 볼륨을 표시한다 (값 표시만 하고 변경 이벤트는 내지 않는다)
        public void SetVolumes(float master, float sfx, float bgm)
        {
            _masterSlider.SetValueWithoutNotify(master);
            _sfxSlider.SetValueWithoutNotify(sfx);
            _bgmSlider.SetValueWithoutNotify(bgm);
        }

        // 창 표시 여부를 바꾼다
        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}