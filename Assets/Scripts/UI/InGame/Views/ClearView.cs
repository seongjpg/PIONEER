// 역할: 클리어 창의 다음 맵으로·월드로 나가기 버튼을 표시한다.
// 의존: CanvasGroup (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 월드의 마지막 맵이면 다음 맵으로 버튼을 숨긴다. 열고 닫기는 CanvasGroup으로 해서 닫혀 있는 동안 클릭을 막지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 클리어 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class ClearView : MonoBehaviour
    {
        [SerializeField] private Button _nextMapButton;
        [SerializeField] private Button _exitToWorldButton;

        private CanvasGroup _canvasGroup;

        public event Action NextMapClicked;
        public event Action ExitToWorldClicked;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _nextMapButton.onClick.AddListener(() => NextMapClicked?.Invoke());
            _exitToWorldButton.onClick.AddListener(() => ExitToWorldClicked?.Invoke());
        }

        // 다음 맵 존재 여부에 맞춰 창을 연다
        public void Show(bool hasNextMap)
        {
            _nextMapButton.gameObject.SetActive(hasNextMap);
            SetVisible(true);
        }

        // 창을 닫는다
        public void Hide()
        {
            SetVisible(false);
        }

        // 보이기·클릭 받기를 함께 켜고 끈다
        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}