// 역할: 붙은 RectTransform을 기기의 Safe Area(노치, 둥근 모서리를 피한 영역)에 맞춘다.
// 의존: 없음 (Screen.safeArea만 읽는다)
// 비고: Canvas(Screen Space - Overlay) 바로 아래 SafeArea 오브젝트에 붙이고, 모든 UI를 그 아래에 둔다 (명세 1.4).
//       화면 회전, 해상도, safeArea가 바뀌면 다음 프레임에 다시 맞춘다. 앵커만 바꾸고 여백(offset)은 0으로 둔다.
using UnityEngine;

namespace Pioneer.UI
{
    // Safe Area에 맞춰 앵커를 바꾸는 컴포넌트
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private ScreenOrientation _lastOrientation;

        // 참조 캐싱
        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
        }

        // 켜질 때 바로 맞춘다
        private void OnEnable()
        {
            Apply();
        }

        // 화면 상태가 바뀌었을 때만 다시 맞춘다
        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea
                || Screen.width != _lastScreenSize.x
                || Screen.height != _lastScreenSize.y
                || Screen.orientation != _lastOrientation)
            {
                Apply();
            }
        }

        // 현재 safeArea를 화면 비율(0~1)로 바꿔 앵커에 넣는다
        private void Apply()
        {
            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = Screen.orientation;

            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
