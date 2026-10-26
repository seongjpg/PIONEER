// 역할: 출발 방향 선택, 실행·정지, 전체 초기화 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 실행·클리어 중에는 실행 버튼이 정지로 바뀌고 방향·초기화는 잠긴다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 실행 패널 View
    public class RunPanelView : MonoBehaviour
    {
        [SerializeField] private Button _upButton;
        [SerializeField] private Button _downButton;
        [SerializeField] private Button _leftButton;
        [SerializeField] private Button _rightButton;
        [SerializeField] private Button _runButton;
        [SerializeField] private Button _resetButton;
        [SerializeField] private TMP_Text _runButtonLabel;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _selectedColor = new Color(0.7f, 0.7f, 0.7f, 1f);

        private bool _isRunning;

        public event Action<Vector2Int> DirectionSelected;
        public event Action RunClicked;
        public event Action StopClicked;
        public event Action ResetClicked;

        // 버튼 리스너 연결
        private void Awake()
        {
            _upButton.onClick.AddListener(() => DirectionSelected?.Invoke(Vector2Int.up));
            _downButton.onClick.AddListener(() => DirectionSelected?.Invoke(Vector2Int.down));
            _leftButton.onClick.AddListener(() => DirectionSelected?.Invoke(Vector2Int.left));
            _rightButton.onClick.AddListener(() => DirectionSelected?.Invoke(Vector2Int.right));
            _runButton.onClick.AddListener(HandleRunButton);
            _resetButton.onClick.AddListener(() => ResetClicked?.Invoke());
        }

        // 선택된 출발 방향을 강조한다
        public void SetDirection(Vector2Int direction)
        {
            Highlight(_upButton, direction == Vector2Int.up);
            Highlight(_downButton, direction == Vector2Int.down);
            Highlight(_leftButton, direction == Vector2Int.left);
            Highlight(_rightButton, direction == Vector2Int.right);
        }

        // 실행 중 여부에 따라 실행·정지 표시를 바꾼다
        public void SetRunning(bool running)
        {
            _isRunning = running;
            if (_runButtonLabel != null) _runButtonLabel.text = running ? "Reset" : "Run";
        }

        // 방향 선택·초기화 버튼의 조작 가능 여부를 바꾼다
        public void SetEditInteractable(bool interactable)
        {
            _upButton.interactable = interactable;
            _downButton.interactable = interactable;
            _leftButton.interactable = interactable;
            _rightButton.interactable = interactable;
            _resetButton.interactable = interactable;
        }

        // 같은 버튼이 실행 중에는 정지, 편집 중에는 실행을 알린다
        private void HandleRunButton()
        {
            if (_isRunning) StopClicked?.Invoke();
            else RunClicked?.Invoke();
        }

        // 버튼 배경색으로 선택 여부를 표시한다
        private void Highlight(Button button, bool selected)
        {
            if (button.image != null) button.image.color = selected ? _selectedColor : _normalColor;
        }
    }
}