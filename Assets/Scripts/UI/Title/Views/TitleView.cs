// 역할: 타이틀 화면의 시작하기·설정·게임 종료 버튼을 표시한다.
// 의존: CanvasGroup (버튼 입력을 이벤트로 TitleUIController에 알린다)
// 비고: 로직 없이 표시와 입력 전달만 하며, 열고 닫기는 CanvasGroup으로 해서 닫혀 있는 동안 클릭을 막지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 타이틀 메뉴 View
    [RequireComponent(typeof(CanvasGroup))]
    public class TitleView : MonoBehaviour
    {
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;

        private CanvasGroup _canvasGroup;

        public event Action StartClicked;
        public event Action SettingsClicked;
        public event Action QuitClicked;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _startButton.onClick.AddListener(() => StartClicked?.Invoke());
            _settingsButton.onClick.AddListener(() => SettingsClicked?.Invoke());
            _quitButton.onClick.AddListener(() => QuitClicked?.Invoke());
        }

        // 화면 표시 여부를 바꾼다 (닫으면 보이지 않고 클릭도 받지 않는다)
        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}