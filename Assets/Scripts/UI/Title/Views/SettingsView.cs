// 역할: 설정 창으로, 볼륨 조절(VolumeSettingsView)과 닫기 버튼을 표시한다.
// 의존: VolumeSettingsView, CanvasGroup (입력을 이벤트로 TitleUIController에 알린다)
// 비고: InGame의 PauseView와 같은 VolumeSettingsView를 쓰며, 열고 닫기는 CanvasGroup으로 한다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 설정 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class SettingsView : MonoBehaviour
    {
        [SerializeField] private VolumeSettingsView _volume;
        [SerializeField] private Button _closeButton;

        private CanvasGroup _canvasGroup;

        public event Action CloseClicked;

        public VolumeSettingsView Volume => _volume;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        }

        // 화면 표시 여부를 바꾼다
        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}