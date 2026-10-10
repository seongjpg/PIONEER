// 역할: 월드별 MapRegistry를 모아 두고 (월드, 맵) 쌍으로 맵 정보를 조회한다.
// 의존: MapRegistry, MapEntry
// 비고: GameManager가 보유하며, Title UI와 MapLoader가 GameManager를 통해 조회한다.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.UI
{
    // 월드 목록 SO, 월드 추가는 MapRegistry 에셋을 목록에 넣으면 된다
    [CreateAssetMenu(menuName = "Pioneer/Map Container")]
    public class MapContainer : ScriptableObject
    {
        [SerializeField] private List<MapRegistry> _worlds;

        public int WorldCount => throw new NotImplementedException();

        // 해당 월드의 MapRegistry를 반환한다
        public MapRegistry GetWorld(int worldIndex) => throw new NotImplementedException();

        // 해당 월드의 맵 개수를 반환한다
        public int GetMapCount(int worldIndex) => throw new NotImplementedException();

        // (월드, 맵) 쌍의 맵 정보를 찾는다
        public bool TryGetEntry(int worldIndex, int mapIndex, out MapEntry entry) => throw new NotImplementedException();

        // 같은 월드에 다음 맵이 있는지 반환한다
        public bool HasNextMap(int worldIndex, int mapIndex) => throw new NotImplementedException();
    }
}
