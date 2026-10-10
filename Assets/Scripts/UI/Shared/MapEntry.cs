// 역할: 맵 1개의 고유 ID, 프리팹, 공 스폰 칸 좌표를 한 묶음으로 담는다.
// 의존: MapRoot(Objects)
// 비고: MapRegistry의 리스트 항목으로 인스펙터에서 편집하며, ID는 진척도 저장 키라 한 번 정하면 바꾸지 않는다.
using System;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵 ID + 맵 프리팹 + 스폰 좌표
    [Serializable]
    public class MapEntry
    {
        [SerializeField] private string _mapId;
        [SerializeField] private MapRoot _mapPrefab;
        [SerializeField] private Vector3Int _spawnCell;

        public string MapId => _mapId;
        public MapRoot MapPrefab => _mapPrefab;
        public Vector3Int SpawnCell => _spawnCell;
    }
}
