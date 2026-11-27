// 역할: 선택 오브젝트 위의 이동 버튼을 누르고 끌 때 화면 좌표를 알리고, 끌지 않고 탭하면 클릭을 알린다.
// 의존: EventSystem (SelectionActionView가 이동 버튼에 붙이고 이벤트를 구독한다)
// 비고: 누르자마자 끌기가 시작되도록 끌기 문턱을 끈다. 놓을 때 포인터가 다른 UI 위면 취소로 알린다.
//       손가락이 EventSystem의 끌기 문턱(Drag Threshold)보다 덜 움직였으면 끌기가 아니라 탭으로 본다 (끌기는 취소로 끝낸다).
//       끌기 중에 이 오브젝트를 끄면 끝 이벤트가 오지 않으므로, SelectionActionView는 끄는 대신 투명하게 숨긴다.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pioneer.UI
{
    // 이동 버튼 끌기·탭 입력
    public class SelectionMoveHandle : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public event Action<Vector2> DragStarted;
        public event Action<Vector2> Dragged;
        // 놓은 화면 좌표, 취소 여부(UI 위에서 놓았거나 거의 움직이지 않음)
        public event Action<Vector2, bool> DragEnded;
        // 끌지 않고 탭함
        public event Action Clicked;

        // 이번 누름에서 문턱보다 멀리 움직였는지
        private bool _moved;

        public bool IsDragging { get; private set; }

        // 누름 시작: 움직임 기록을 비운다
        public void OnPointerDown(PointerEventData eventData)
        {
            _moved = false;
        }

        // 뗌: 움직이지 않았으면 탭 (끝 이벤트보다 먼저 온다)
        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_moved) Clicked?.Invoke();
        }

        // 누르자마자 끌기가 시작되게 한다
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        // 끌기 시작
        public void OnBeginDrag(PointerEventData eventData)
        {
            IsDragging = true;
            DragStarted?.Invoke(eventData.position);
        }

        // 끄는 중 위치 (문턱을 넘으면 탭이 아니다)
        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            if (!_moved && (eventData.position - eventData.pressPosition).sqrMagnitude > Threshold * Threshold) _moved = true;
            Dragged?.Invoke(eventData.position);
        }

        // 놓음: 거의 움직이지 않았거나 포인터 아래가 UI면 취소
        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            IsDragging = false;
            bool overUi = eventData.pointerCurrentRaycast.gameObject != null;
            DragEnded?.Invoke(eventData.position, !_moved || overUi);
        }

        // 탭과 끌기를 가르는 거리 (픽셀)
        private static float Threshold => EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;
    }
}
