// 역할: 일시정지 창으로, 볼륨 조절(VolumeSettingsView)과 게임에서 나가기·재개 버튼을 표시한다.
// 의존: VolumeSettingsView, CanvasGroup (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 열고 닫기는 CanvasGroup으로 해서, 닫혀 있어도 오브젝트는 켜진 채 클릭을 막지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 일시정지 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class PauseView : MonoBehaviour
    {
        [SerializeField] private VolumeSettingsView _volume;
        [SerializeField] private Button _exitButton;
        [SerializeField] private Button _resumeButton;

        private CanvasGroup _canvasGroup;

        public event Action ExitClicked;
        public event Action ResumeClicked;

        public VolumeSettingsView Volume => _volume;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _exitButton.onClick.AddListener(() => ExitClicked?.Invoke());
            _resumeButton.onClick.AddListener(() => ResumeClicked?.Invoke());
        }

        // 창 표시 여부를 바꾼다 (닫으면 보이지 않고 클릭도 받지 않는다)
        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}