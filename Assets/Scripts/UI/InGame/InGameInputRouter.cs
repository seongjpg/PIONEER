// 역할: 터치를 탭·길게 누름·드래그·핀치 이벤트로 바꾸고, 시작 위치(리스트/맵)로 구분해 알린다.
// 의존: Input Manager(Input.touchCount·GetTouch·마우스), RectTransformUtility, EventSystem
// 비고: 에디터에서는 마우스(왼쪽 버튼 = 한 손가락, 휠 = 핀치)로 같은 이벤트를 낸다. UI 위 입력은 맵 이벤트로 보내지 않는다.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pioneer.UI
{
    // 터치 입력 해석과 이벤트 분배
    public class InGameInputRouter : MonoBehaviour
    {
        // 한 번의 누름이 어떤 제스처로 판정되었는지 나타낸다
        private enum Gesture { None, ListPending, ListDrag, MapPending, MapPan, MapLongPress, Ignored, Pinch }

        // 마우스 입력에 쓰는 가상 손가락 번호 (EventSystem 규약)
        private const int MousePointerId = -1;

        [SerializeField] private RectTransform _objectListArea;
        [SerializeField] private Camera _uiCamera;
        [SerializeField] private float _longPressSeconds = 0.4f;
        [SerializeField] private float _dragThresholdPixels = 15f;
        [SerializeField] private float _wheelZoomStep = 0.1f;

        private bool _isEnabled;
        private Gesture _gesture;
        private Vector2 _startPosition;
        private Vector2 _lastPosition;
        private float _startTime;
        private float _lastPinchDistance;

        public event Action<Vector2> MapTapped;
        public event Action<Vector2> MapLongPressed;
        public event Action<Vector2> MapLongPressDragMoved;
        public event Action<Vector2> MapLongPressDragEnded;
        public event Action<Vector2> MapPanned;
        public event Action<float, Vector2> Pinched;
        public event Action<Vector2> ListDragStarted;
        public event Action<Vector2> ListDragMoved;
        public event Action<Vector2> ListDragEnded;

        // 터치가 마우스 입력으로도 들어와 두 번 처리되는 것을 막는다
        private void Awake()
        {
            Input.simulateMouseWithTouches = false;
            _isEnabled = true;
        }

        // 매 프레임 터치 상태를 읽어 제스처를 판정한다
        private void Update()
        {
            if (!_isEnabled) return;

            int touchCount = Input.touchCount;
            if (touchCount >= 2)
            {
                ProcessPinch(Input.GetTouch(0), Input.GetTouch(1));
                return;
            }

            // 핀치가 끝나 손가락 하나가 남으면 손을 다 뗄 때까지 무시한다
            if (_gesture == Gesture.Pinch) _gesture = Gesture.Ignored;

            if (touchCount == 1)
            {
                ProcessSingleTouch(Input.GetTouch(0));
                return;
            }

            if (_gesture == Gesture.Ignored) _gesture = Gesture.None;
            ProcessMouse();
        }

        // 입력 처리 여부를 바꾼다 (일시정지·클리어 창이 열린 동안 입력 전체를 끈다)
        public void SetEnabled(bool isEnabled)
        {
            _isEnabled = isEnabled;
            _gesture = Gesture.None;
        }

        // 터치가 버튼 등 UI 위에 있는지 반환한다
        private bool IsOverUI(int fingerId)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;
            return fingerId == MousePointerId
                ? eventSystem.IsPointerOverGameObject()
                : eventSystem.IsPointerOverGameObject(fingerId);
        }

        // 화면 좌표가 오브젝트 리스트 영역 안인지 반환한다
        private bool IsOverObjectList(Vector2 screenPosition)
        {
            return _objectListArea != null
                && RectTransformUtility.RectangleContainsScreenPoint(_objectListArea, screenPosition, _uiCamera);
        }

        // 한 손가락 입력을 탭·길게 누름·드래그로 판정한다
        private void ProcessSingleTouch(Touch touch)
        {
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    PointerDown(touch.position, touch.fingerId);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    PointerHeld(touch.position);
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    PointerUp(touch.position, touch.fingerId);
                    break;
            }
        }

        // 두 손가락 입력을 핀치로 판정한다
        private void ProcessPinch(Touch first, Touch second)
        {
            float distance = Vector2.Distance(first.position, second.position);
            if (_gesture != Gesture.Pinch)
            {
                _gesture = Gesture.Pinch;
                _lastPinchDistance = distance;
                return;
            }

            if (_lastPinchDistance > 0f && distance > 0f)
            {
                Pinched?.Invoke(distance / _lastPinchDistance, (first.position + second.position) * 0.5f);
            }
            _lastPinchDistance = distance;
        }

        // 디버깅용. 마우스를 한 손가락 터치처럼, 휠을 핀치처럼 처리한다
        private void ProcessMouse()
        {
            Vector2 position = Input.mousePosition;

            if (Input.GetMouseButtonDown(0)) PointerDown(position, MousePointerId);
            else if (Input.GetMouseButton(0)) PointerHeld(position);
            else if (Input.GetMouseButtonUp(0)) PointerUp(position, MousePointerId);

            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && !IsOverUI(MousePointerId)) Pinched?.Invoke(1f + wheel * _wheelZoomStep, position);
        }

        // 누른 위치로 리스트·맵·기타 UI를 구분한다
        private void PointerDown(Vector2 position, int fingerId)
        {
            _startPosition = position;
            _lastPosition = position;
            _startTime = Time.unscaledTime;

            if (IsOverObjectList(position)) _gesture = Gesture.ListPending;
            else if (IsOverUI(fingerId)) _gesture = Gesture.Ignored;
            else _gesture = Gesture.MapPending;
        }

        // 누르고 있는 동안 드래그·길게 누름을 판정하고 이동을 알린다
        private void PointerHeld(Vector2 position)
        {
            Vector2 delta = position - _lastPosition;
            bool movedEnough = (position - _startPosition).sqrMagnitude > _dragThresholdPixels * _dragThresholdPixels;

            switch (_gesture)
            {
                case Gesture.ListPending:
                    if (movedEnough)
                    {
                        _gesture = Gesture.ListDrag;
                        ListDragStarted?.Invoke(_startPosition);
                        ListDragMoved?.Invoke(position);
                    }
                    break;
                case Gesture.ListDrag:
                    if (delta != Vector2.zero) ListDragMoved?.Invoke(position);
                    break;
                case Gesture.MapPending:
                    if (movedEnough)
                    {
                        _gesture = Gesture.MapPan;
                        MapPanned?.Invoke(delta);
                    }
                    else if (Time.unscaledTime - _startTime >= _longPressSeconds)
                    {
                        _gesture = Gesture.MapLongPress;
                        MapLongPressed?.Invoke(position);
                    }
                    break;
                case Gesture.MapPan:
                    if (delta != Vector2.zero) MapPanned?.Invoke(delta);
                    break;
                case Gesture.MapLongPress:
                    if (delta != Vector2.zero) MapLongPressDragMoved?.Invoke(position);
                    break;
            }

            _lastPosition = position;
        }

        // 뗄 때 탭·드래그 종료를 알린다 (UI 위에서 놓으면 드래그를 취소한다)
        private void PointerUp(Vector2 position, int fingerId)
        {
            switch (_gesture)
            {
                case Gesture.MapPending:
                    MapTapped?.Invoke(position);
                    break;
                case Gesture.ListDrag:
                    if (!IsOverUI(fingerId)) ListDragEnded?.Invoke(position);
                    break;
                case Gesture.MapLongPress:
                    if (!IsOverUI(fingerId)) MapLongPressDragEnded?.Invoke(position);
                    break;
            }

            _gesture = Gesture.None;
        }
    }
}