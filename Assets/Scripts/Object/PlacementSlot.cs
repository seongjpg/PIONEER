// 역할: 배치 오브젝트 하나와 맵에서 주어지는 개수를 한 쌍으로 담는다.
// 의존: PlaceableTile
// PlacementInventory의 인스펙터 리스트 항목으로 편집한다.

using System;
using UnityEngine;

namespace Pioneer.Objects
{
    // 배치 오브젝트 + 제공 개수
    [Serializable]
    public struct PlacementSlot
    {
        [SerializeField] private PlaceableTile _tile;
        [SerializeField] private int _count;

        public PlaceableTile Tile => _tile;
        public int Count => _count;
    }
}
