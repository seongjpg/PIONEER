// 역할: 출발 방향 선택, 실행·정지, 전체 초기화 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 실행 중에는 버튼이 정지로 바뀌고 방향·초기화는 잠긴다.
using System;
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

        public event Action<Vector2Int> DirectionSelected;
        public event Action RunClicked;
        public event Action StopClicked;
        public event Action ResetClicked;

        // 버튼 리스너 연결
        private void Awake() { }

        // 선택된 출발 방향을 강조한다
        public void SetDirection(Vector2Int direction) => throw new NotImplementedException();

        // 실행 중 여부에 따라 실행·정지 표시를 바꾼다
        public void SetRunning(bool running) => throw new NotImplementedException();

        // 방향 선택·초기화 버튼의 조작 가능 여부를 바꾼다
        public void SetEditInteractable(bool interactable) => throw new NotImplementedException();
    }
}
