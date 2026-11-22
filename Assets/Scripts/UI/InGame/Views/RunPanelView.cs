// 역할: 실행·정지, 전체 초기화 버튼과 런 버튼의 준비 상태를 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 실행·클리어 중에는 실행 버튼이 정지로 바뀌고 초기화는 잠긴다.
//       준비(모든 오브젝트를 놓음) 판단은 InGameUIController가 하고, 이 View는 SetReady로 받은 값만 표시한다 (명세 3.3 런 버튼).
//       실행 중 표시는 명세 10장 4번이 정해질 때까지 글자만 바꾼다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 실행 패널 View
    public class RunPanelView : MonoBehaviour
    {
        [SerializeField] private Button _runButton;
        [SerializeField] private Button _resetButton;
        [SerializeField] private TMP_Text _runButtonLabel;

        [Header("런 버튼 글자")]
        [SerializeField] private string _runText = "런";
        [SerializeField] private string _stopText = "Reset";

        [Header("런 버튼 준비 상태 (명세 3.3)")]
        [SerializeField] private Graphic _runBorder;
        [SerializeField] private Graphic _runLed;
        [SerializeField] private GameObject _readyGlow;
        [SerializeField] private Color _borderDefault = new Color32(0xe8, 0x70, 0x40, 0x59);
        [SerializeField] private Color _borderReady = new Color32(0xe8, 0x70, 0x40, 0xff);
        [SerializeField] private Color _ledDefault = new Color32(0xe8, 0x70, 0x40, 0x66);
        [SerializeField] private Color _ledReady = new Color32(0xe8, 0x70, 0x40, 0xff);

        private bool _isRunning;

        public event Action RunClicked;
        public event Action StopClicked;
        public event Action ResetClicked;

        // 버튼 리스너 연결과 처음 모양(기본 상태) 적용
        private void Awake()
        {
            _runButton.onClick.AddListener(HandleRunButton);
            _resetButton.onClick.AddListener(() => ResetClicked?.Invoke());
            SetReady(false);
        }

        // 실행 중 여부에 따라 실행·정지 표시를 바꾼다
        public void SetRunning(bool running)
        {
            _isRunning = running;
            if (_runButtonLabel != null) _runButtonLabel.text = running ? _stopText : _runText;
        }

        // 초기화 버튼의 조작 가능 여부를 바꾼다
        public void SetEditInteractable(bool interactable)
        {
            _resetButton.interactable = interactable;
        }

        // 런 버튼을 준비 상태(테두리·LED 100%, glow-ready) 또는 기본 상태로 바로 바꾼다
        public void SetReady(bool ready)
        {
            if (_runBorder != null) _runBorder.color = ready ? _borderReady : _borderDefault;
            if (_runLed != null) _runLed.color = ready ? _ledReady : _ledDefault;
            if (_readyGlow != null) _readyGlow.SetActive(ready);
        }

        // 같은 버튼이 실행 중에는 정지, 편집 중에는 실행을 알린다
        private void HandleRunButton()
        {
            if (_isRunning) StopClicked?.Invoke();
            else RunClicked?.Invoke();
        }
    }
}
