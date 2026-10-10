// 역할: 배치 가능한 오브젝트 슬롯과 남은 수량, 선택 상태를 표시한다.
// 의존: PlacementSlot·PlaceableTile(Objects) (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 드래그 판정은 InGameInputRouter가 하고, 이 View는 좌표에 해당하는 슬롯만 알려준다.
using System;
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 오브젝트 목록 View
    public class ObjectListView : MonoBehaviour
    {
        [SerializeField] private RectTransform _slotRoot;
        [SerializeField] private Button _slotPrefab;

        public event Action<PlaceableTile> ObjectSelected;

        // 맵의 배치 슬롯 목록으로 슬롯 UI를 만든다
        public void Build(IReadOnlyList<PlacementSlot> slots) => throw new NotImplementedException();

        // 슬롯의 남은 수량을 표시한다
        public void SetCount(PlaceableTile tile, int remaining) => throw new NotImplementedException();

        // 선택된 슬롯을 강조한다
        public void SetSelected(PlaceableTile tile) => throw new NotImplementedException();

        // 목록 조작 가능 여부를 바꾼다
        public void SetInteractable(bool interactable) => throw new NotImplementedException();

        // 화면 좌표 아래의 슬롯 오브젝트를 찾는다
        public bool TryGetTileAt(Vector2 screenPosition, out PlaceableTile tile) => throw new NotImplementedException();
    }
}
