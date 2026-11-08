// 역할: 맵별로 주어진 배치 오브젝트와 남은 수량을 관리하고 변경을 알린다.
// 의존: PlacementSlot, PlaceableTile
// 맵 프리팹에 붙으며, 인스펙터에서 오브젝트와 개수를 PlacementSlot 리스트로 지정한다.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.Objects
{
    // 맵별 배치 가능 수량
    public class PlacementInventory : MonoBehaviour
    {
        [SerializeField] private List<PlacementSlot> _slots;

        private readonly Dictionary<PlaceableTile, int> _remaining = new Dictionary<PlaceableTile, int>();

        public event Action<PlaceableTile, int> CountChanged;

        public IReadOnlyList<PlacementSlot> Slots => _slots;

        // 인스펙터 값으로 남은 수량을 초기화한다
        private void Awake()
        {
            ResetAll();
        }

        // 남은 수량을 반환한다
        public int GetRemaining(PlaceableTile tile)
        {
            return tile != null && _remaining.TryGetValue(tile, out int count) ? count : 0;
        }

        // 수량을 하나 쓴다
        public bool TryConsume(PlaceableTile tile)
        {
            int count = GetRemaining(tile);
            if (count <= 0) return false;

            _remaining[tile] = count - 1;
            CountChanged?.Invoke(tile, count - 1);
            return true;
        }

        // 수량을 하나 돌려받는다 (처음 주어진 개수를 넘지 않는다)
        public void Refund(PlaceableTile tile)
        {
            if (tile == null || !_remaining.ContainsKey(tile)) return;

            int next = Mathf.Min(_remaining[tile] + 1, GetInitialCount(tile));
            _remaining[tile] = next;
            CountChanged?.Invoke(tile, next);
        }

        // 모든 수량을 처음 값으로 되돌린다
        public void ResetAll()
        {
            _remaining.Clear();
            for (int i = 0; i < _slots.Count; i++)
            {
                PlacementSlot slot = _slots[i];
                if (slot.Tile == null) continue;
                _remaining[slot.Tile] = slot.Count;
                CountChanged?.Invoke(slot.Tile, slot.Count);
            }
        }

        // 슬롯에 지정된 처음 개수를 반환한다
        private int GetInitialCount(PlaceableTile tile)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Tile == tile) return _slots[i].Count;
            }
            return 0;
        }
    }
}
