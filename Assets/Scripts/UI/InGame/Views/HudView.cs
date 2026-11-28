// 역할: 맵 번호와 일시정지 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 로직 없이 표시와 입력 전달만 한다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 상단 HUD View
    public class HudView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _mapLabel;
        [SerializeField] private Button _pauseButton;

        public event Action PauseClicked;

        // 버튼 리스너 연결
        private void Awake()
        {
            _pauseButton.onClick.AddListener(() => PauseClicked?.Invoke());
        }

        // 현재 맵 번호를 "월드-맵" 형식으로 표시한다 (내부 번호는 0부터, 표시는 1부터)
        public void SetMapLabel(int worldIndex, int mapIndex)
        {
            _mapLabel.text = $"Stage{FormatStage(worldIndex, mapIndex)}";
        }

        // 스테이지 번호 글자 "월드-맵" (내부 번호는 0부터, 표시는 1부터). 일시정지·클리어 창도 같이 쓴다
        public static string FormatStage(int worldIndex, int mapIndex)
        {
            return $"{worldIndex + 1}-{mapIndex + 1}";
        }
    }
}