// 역할: 터치를 탭·드래그·핀치 이벤트로 바꾸고, 시작 위치(리스트/맵/선택된 오브젝트)로 구분해 알린다.
// 의존: Input Manager(Input.touchCount·GetTouch·마우스), RectTransformUtility, EventSystem
// 비고: 에디터에서는 마우스(왼쪽 버튼 = 한 손가락, 휠 = 핀치)로 같은 이벤트를 낸다. UI 위 입력은 맵 이벤트로 보내지 않는다.
//       목록 드래그는 SetListHitTest로 받은 판정(InGameUIController가 ObjectListView 슬롯으로 정함)이 참인 곳에서만 시작한다.
//       오브젝트 드래그는 SetObjectDragHitTest로 받은 판정(PlacementController가 선택된 칸으로 정함)이 참인 곳에서만 시작하고,
//       그 밖의 맵 드래그는 카메라 이동(MapPanned)이다.
//       서랍이 접히면 슬롯이 없으므로, 서랍 빈자리의 탭·드래그는 맵 입력이 된다.
//       UI 위에서 놓거나 입력이 꺼지면 드래그 취소 이벤트를 낸다. TryGetPointer는 배치 미리보기가 매 프레임 읽는다.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pioneer.UI
{
    // 터치 입력 해석과 이벤트 분배
    public class InGameInputRouter : MonoBehaviour
    {
        // 한 번의 누름이 어떤 제스처로 판정되었는지 나타낸다
        private enum Gesture { None, ListPending, ListDrag, MapPending, MapPan, ObjectDrag, BallSwipe, Ignored, Pinch }

        // 마우스 입력에 쓰는 가상 손가락 번호 (EventSystem 규약)
        private const int MousePointerId = -1;

        [SerializeField] private float _dragThresholdPixels = 15f;
        [SerializeField] private float _wheelZoomStep = 0.1f;

        private bool _isEnabled;
        private Gesture _gesture;
        private Vector2 _startPosition;
        private Vector2 _lastPosition;
        private float _lastPinchDistance;
        // 맵을 누른 위치가 선택된 오브젝트 위였는지 (움직이면 카메라 이동 대신 오브젝트 드래그)
        private bool _pressedOnObject;
        // 맵을 누른 위치가 공 위였는지 (움직이면 카메라 이동 대신 공 방향 스와이프)
        private bool _pressedOnBall;
        private Func<Vector2, bool> _listHitTest;
        private Func<Vector2, bool> _objectDragHitTest;
        private Func<Vector2, bool> _ballHitTest;

        public event Action<Vector2> MapTapped;
        public event Action<Vector2> MapPanned;
        public event Action<float, Vector2> Pinched;
        public event Action<Vector2> ListDragStarted;
        public event Action<Vector2> ListDragMoved;
        public event Action<Vector2> ListDragEnded;
        public event Action<Vector2> ObjectDragStarted;
        public event Action<Vector2> ObjectDragMoved;
        public event Action<Vector2> ObjectDragEnded;
        // 공 위에서 시작한 스와이프를 뗐을 때 (누른 화면 좌표, 뗀 화면 좌표)
        public event Action<Vector2, Vector2> BallSwiped;
        // 공 위를 누른 순간 (누른 화면 좌표)
        public event Action<Vector2> BallPressed;
        // 공 스와이프 중 (누른 화면 좌표, 지금 화면 좌표)
        public event Action<Vector2, Vector2> BallSwipeMoved;
        // 공 스와이프가 놓이지 않고 끝남 (핀치, 입력 꺼짐)
        public event Action BallSwipeCanceled;
        // UI 위에서 놓았거나 입력이 꺼져 드래그가 놓이지 않고 끝났을 때
        public event Action ListDragCanceled;
        public event Action ObjectDragCanceled;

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
            if (!isEnabled) CancelDrag();
            _isEnabled = isEnabled;
            _gesture = Gesture.None;
        }

        // 지금 누르거나 끌고 있는 맵 위 위치, 또는 아무것도 누르지 않을 때의 마우스 위치를 반환한다 (배치 미리보기용)
        // 목록 슬롯을 누르기만 한 상태, 핀치, UI 위 입력에서는 위치가 없다
        public bool TryGetPointer(out Vector2 screenPosition)
        {
            screenPosition = _lastPosition;
            if (!_isEnabled) return false;

            switch (_gesture)
            {
                case Gesture.ListDrag:
                case Gesture.MapPending:
                case Gesture.MapPan:
                case Gesture.ObjectDrag:
                    return true;
                case Gesture.None:
                    if (Input.touchCount > 0 || !Input.mousePresent || IsOverUI(MousePointerId)) return false;
                    screenPosition = Input.mousePosition;
                    return true;
                default:
                    return false;
            }
        }

        // 진행 중인 드래그를 놓지 않고 끝냈음을 알린다
        private void CancelDrag()
        {
            if (_gesture == Gesture.ListDrag) ListDragCanceled?.Invoke();
            else if (_gesture == Gesture.ObjectDrag) ObjectDragCanceled?.Invoke();
            else if (_gesture == Gesture.BallSwipe) BallSwipeCanceled?.Invoke();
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

        // 목록 드래그를 시작할 수 있는 위치인지 판정할 함수를 정한다 (null이면 목록 드래그 없음)
        public void SetListHitTest(Func<Vector2, bool> hitTest)
        {
            _listHitTest = hitTest;
        }

        // 오브젝트 드래그를 시작할 수 있는 위치인지 판정할 함수를 정한다 (null이면 맵 드래그는 모두 카메라 이동)
        public void SetObjectDragHitTest(Func<Vector2, bool> hitTest)
        {
            _objectDragHitTest = hitTest;
        }

        // 공 방향 스와이프를 시작할 수 있는 위치인지 판정할 함수를 정한다 (null이면 공 스와이프 없음)
        public void SetBallHitTest(Func<Vector2, bool> hitTest)
        {
            _ballHitTest = hitTest;
        }

        // 화면 좌표가 오브젝트 목록의 슬롯 위인지 반환한다
        private bool IsOverObjectList(Vector2 screenPosition)
        {
            return _listHitTest != null && _listHitTest(screenPosition);
        }

        // 화면 좌표가 끌어서 옮길 수 있는 오브젝트 위인지 반환한다
        private bool IsOverDraggableObject(Vector2 screenPosition)
        {
            return _objectDragHitTest != null && _objectDragHitTest(screenPosition);
        }

        // 한 손가락 입력을 탭·드래그로 판정한다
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

        // 두 손가락 입력을 핀치로 판정한다 (오브젝트를 끌던 중이면 놓지 않고 취소한다)
        private void ProcessPinch(Touch first, Touch second)
        {
            float distance = Vector2.Distance(first.position, second.position);
            if (_gesture != Gesture.Pinch)
            {
                CancelDrag();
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
            _pressedOnObject = false;
            _pressedOnBall = false;

            if (IsOverObjectList(position)) _gesture = Gesture.ListPending;
            else if (IsOverUI(fingerId)) _gesture = Gesture.Ignored;
            else
            {
                _gesture = Gesture.MapPending;
                _pressedOnObject = IsOverDraggableObject(position);
                _pressedOnBall = !_pressedOnObject && _ballHitTest != null && _ballHitTest(position);
                if (_pressedOnBall) BallPressed?.Invoke(position);
            }
        }

        // 누르고 있는 동안 드래그를 판정하고 이동을 알린다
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
                    if (!movedEnough) break;
                    if (_pressedOnObject)
                    {
                        _gesture = Gesture.ObjectDrag;
                        ObjectDragStarted?.Invoke(_startPosition);
                        ObjectDragMoved?.Invoke(position);
                    }
                    else if (_pressedOnBall)
                    {
                        _gesture = Gesture.BallSwipe;
                        BallSwipeMoved?.Invoke(_startPosition, position);
                    }
                    else
                    {
                        _gesture = Gesture.MapPan;
                        MapPanned?.Invoke(delta);
                    }
                    break;
                case Gesture.MapPan:
                    if (delta != Vector2.zero) MapPanned?.Invoke(delta);
                    break;
                case Gesture.ObjectDrag:
                    if (delta != Vector2.zero) ObjectDragMoved?.Invoke(position);
                    break;
                case Gesture.BallSwipe:
                    if (delta != Vector2.zero) BallSwipeMoved?.Invoke(_startPosition, position);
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
                    else ListDragCanceled?.Invoke();
                    break;
                case Gesture.ObjectDrag:
                    if (!IsOverUI(fingerId)) ObjectDragEnded?.Invoke(position);
                    else ObjectDragCanceled?.Invoke();
                    break;
                case Gesture.BallSwipe:
                    BallSwiped?.Invoke(_startPosition, position);
                    break;
            }

            _gesture = Gesture.None;
        }
    }
}
