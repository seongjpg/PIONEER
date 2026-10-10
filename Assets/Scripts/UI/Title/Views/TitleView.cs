// 역할: 타이틀 화면의 시작하기·설정·게임 종료 버튼을 표시한다.
// 의존: 없음 (버튼 입력을 이벤트로 TitleUIController에 알린다)
// 비고: 로직 없이 표시와 입력 전달만 한다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 타이틀 메뉴 View
    public class TitleView : MonoBehaviour
    {
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;

        public event Action StartClicked;
        public event Action SettingsClicked;
        public event Action QuitClicked;

        // 버튼 리스너 연결
        private void Awake() { }

        // 화면 표시 여부를 바꾼다
        public void SetVisible(bool visible) => throw new NotImplementedException();
    }
}
