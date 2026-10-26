// 역할: 클리어 창의 다음 맵으로·월드로 나가기 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 월드의 마지막 맵이면 다음 맵으로 버튼을 숨긴다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 클리어 창 View
    public class ClearView : MonoBehaviour
    {
        [SerializeField] private Button _nextMapButton;
        [SerializeField] private Button _exitToWorldButton;

        public event Action NextMapClicked;
        public event Action ExitToWorldClicked;

        // 버튼 리스너 연결
        private void Awake()
        {
            _nextMapButton.onClick.AddListener(() => NextMapClicked?.Invoke());
            _exitToWorldButton.onClick.AddListener(() => ExitToWorldClicked?.Invoke());
        }

        // 다음 맵 존재 여부에 맞춰 창을 연다
        public void Show(bool hasNextMap)
        {
            _nextMapButton.gameObject.SetActive(hasNextMap);
            gameObject.SetActive(true);
        }

        // 창을 닫는다
        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}