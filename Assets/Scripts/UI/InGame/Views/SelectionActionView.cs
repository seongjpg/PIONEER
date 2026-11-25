// 역할: 맵에서 고른 배치 오브젝트 옆에 삭제 아이콘을, 위에 회전 아이콘을 띄운다.
// 의존: Canvas (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 위치(선택된 칸 왼쪽 변 가운데와 위쪽 변 가운데의 화면 좌표)는 InGameUIController가 매 프레임 넘겨 준다.
//       위치와 화면 가장자리 보정은 이 오브젝트가 아니라 최상위 Canvas를 기준으로 계산하므로, 이 오브젝트의 크기·스케일과 상관없다.
//       Canvas가 Screen Space - Camera면 그 Canvas의 카메라로 좌표를 바꾼다.
//       삭제 버튼의 Pivot을 오른쪽 가운데(1, 0.5)로 두면 칸 왼쪽에, 회전 버튼의 Pivot을 아래 가운데(0.5, 0)로 두면 칸 위쪽에 붙는다.
//       버튼은 UI라서 누르면 InGameInputRouter가 맵 탭으로 보내지 않는다. 숨길 때는 버튼을 꺼 터치를 막지 않게 한다.
//       이 View는 버튼들의 부모에 붙인다. 버튼 자신에 붙이면 숨길 때 View도 꺼진다. 회전 버튼이 비어 있으면 삭제만 동작한다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 선택 오브젝트 조작 아이콘 View
    public class SelectionActionView : MonoBehaviour
    {
        [SerializeField] private Button _deleteButton;
        [SerializeField] private Vector2 _deleteOffset = new Vector2(-12f, 0f);
        [SerializeField] private Button _rotateButton;
        [SerializeField] private Vector2 _rotateOffset = new Vector2(0f, 12f);
        [SerializeField] private float _edgePadding = 8f;

        private readonly Vector3[] _corners = new Vector3[4];
        private Canvas _rootCanvas;
        private RectTransform _canvasRect;

        public event Action DeleteClicked;
        public event Action RotateClicked;

        // 버튼 리스너 연결과 처음 상태(숨김)
        private void Awake()
        {
            _deleteButton.onClick.AddListener(() => DeleteClicked?.Invoke());
            if (_rotateButton != null) _rotateButton.onClick.AddListener(() => RotateClicked?.Invoke());
            Hide();
        }

        // 선택된 칸 왼쪽 변 가운데에 삭제 아이콘을, 회전할 수 있으면 위쪽 변 가운데에 회전 아이콘을 보인다
        public void Show(Vector2 leftAnchorScreen, Vector2 topAnchorScreen, bool canRotate)
        {
            if (!CacheCanvas()) return;

            SetVisible(_deleteButton, true);
            Place((RectTransform)_deleteButton.transform, leftAnchorScreen, _deleteOffset);

            if (_rotateButton == null) return;
            SetVisible(_rotateButton, canRotate);
            if (canRotate) Place((RectTransform)_rotateButton.transform, topAnchorScreen, _rotateOffset);
        }

        // 아이콘을 모두 숨긴다
        public void Hide()
        {
            SetVisible(_deleteButton, false);
            SetVisible(_rotateButton, false);
        }

        // 버튼을 켜거나 끈다 (바뀔 때만, 비어 있으면 건너뜀)
        private static void SetVisible(Button button, bool visible)
        {
            if (button != null && button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
        }

        // 최상위 Canvas와 그 RectTransform을 찾아 둔다
        private bool CacheCanvas()
        {
            if (_canvasRect != null) return true;

            Canvas canvas = GetComponentInParent<Canvas>(true);
            if (canvas == null) return false;

            _rootCanvas = canvas.rootCanvas;
            _canvasRect = _rootCanvas.transform as RectTransform;
            return _canvasRect != null;
        }

        // 화면 좌표 + 오프셋 위치에 아이콘을 두고, Canvas 밖으로 나간 만큼 안쪽으로 민다
        private void Place(RectTransform icon, Vector2 screenPosition, Vector2 offset)
        {
            Camera uiCamera = _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _rootCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPosition, uiCamera, out Vector2 local)) return;

            icon.position = _canvasRect.TransformPoint(local + offset);

            icon.GetWorldCorners(_corners);
            Vector2 min = _canvasRect.InverseTransformPoint(_corners[0]);
            Vector2 max = _canvasRect.InverseTransformPoint(_corners[2]);
            Rect area = _canvasRect.rect;
            Vector2 shift = Vector2.zero;

            if (min.x < area.xMin + _edgePadding) shift.x = area.xMin + _edgePadding - min.x;
            else if (max.x > area.xMax - _edgePadding) shift.x = area.xMax - _edgePadding - max.x;
            if (min.y < area.yMin + _edgePadding) shift.y = area.yMin + _edgePadding - min.y;
            else if (max.y > area.yMax - _edgePadding) shift.y = area.yMax - _edgePadding - max.y;

            if (shift != Vector2.zero) icon.position = _canvasRect.TransformPoint(local + offset + shift);
        }
    }
}
