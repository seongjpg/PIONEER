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
        private void Awake() { }

        // 현재 맵 번호를 표시한다
        public void SetMapLabel(int worldIndex, int mapIndex) => throw new NotImplementedException();
    }
}
