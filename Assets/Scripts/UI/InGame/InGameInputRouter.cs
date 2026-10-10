// 역할: 터치를 탭·길게 누름·드래그·핀치 이벤트로 바꾸고, 시작 위치(리스트/맵)로 구분해 알린다.
// 의존: Input Manager(Input.touchCount·GetTouch), RectTransformUtility, EventSystem
// 비고: UI 위 터치는 맵 이벤트로 보내지 않으며, 런 중 배치 차단은 PlacementController가 맡아 팬·줌은 계속 동작한다.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pioneer.UI
{
    // 터치 입력 해석과 이벤트 분배
    public class InGameInputRouter : MonoBehaviour
    {
        [SerializeField] private RectTransform _objectListArea;
        [SerializeField] private float _longPressSeconds;
        [SerializeField] private float _dragThresholdPixels;

        private bool _isEnabled;

        public event Action<Vector2> MapTapped;
        public event Action<Vector2> MapLongPressed;
        public event Action<Vector2> MapLongPressDragMoved;
        public event Action<Vector2> MapLongPressDragEnded;
        public event Action<Vector2> MapPanned;
        public event Action<float, Vector2> Pinched;
        public event Action<Vector2> ListDragStarted;
        public event Action<Vector2> ListDragMoved;
        public event Action<Vector2> ListDragEnded;

        // 매 프레임 터치 상태를 읽어 제스처를 판정한다
        private void Update() { }

        // 일시정지·클리어 창이 열린 동안 입력 전체를 끄고 켠다
        public void SetEnabled(bool isEnabled) => throw new NotImplementedException();

        // 터치가 버튼 등 UI 위에 있는지 반환한다
        private bool IsOverUI(int fingerId) => throw new NotImplementedException();

        // 화면 좌표가 오브젝트 리스트 영역 안인지 반환한다
        private bool IsOverObjectList(Vector2 screenPosition) => throw new NotImplementedException();

        // 한 손가락 입력을 탭·길게 누름·드래그로 판정한다
        private void ProcessSingleTouch(Touch touch) => throw new NotImplementedException();

        // 두 손가락 입력을 핀치로 판정한다
        private void ProcessPinch(Touch first, Touch second) => throw new NotImplementedException();
    }
}
