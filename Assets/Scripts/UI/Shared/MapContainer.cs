// 역할: 월드별 MapRegistry를 모아 두고 (월드, 맵) 쌍이나 맵 씬 이름으로 맵 정보를 조회한다.
// 의존: MapRegistry, MapEntry
// 비고: GameManager가 보유하며, Title UI와 MapLoader가 GameManager를 통해 조회한다. 씬 이름 조회는 맵 씬을 먼저 연 경우에 쓴다.
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.UI
{
    // 월드 목록 SO, 월드 추가는 MapRegistry 에셋을 목록에 넣으면 된다
    [CreateAssetMenu(menuName = "Pioneer/Map Container")]
    public class MapContainer : ScriptableObject
    {
        [SerializeField] private List<MapRegistry> _worlds;

        public int WorldCount => _worlds != null ? _worlds.Count : 0;

        // 해당 월드의 MapRegistry를 반환한다
        public MapRegistry GetWorld(int worldIndex)
        {
            return worldIndex >= 0 && worldIndex < WorldCount ? _worlds[worldIndex] : null;
        }

        // 해당 월드의 맵 개수를 반환한다
        public int GetMapCount(int worldIndex)
        {
            MapRegistry world = GetWorld(worldIndex);
            return world != null ? world.MapCount : 0;
        }

        // (월드, 맵) 쌍의 맵 정보를 찾는다 (씬이 연결된 맵만)
        public bool TryGetEntry(int worldIndex, int mapIndex, out MapEntry entry)
        {
            MapRegistry world = GetWorld(worldIndex);
            entry = world != null ? world.GetEntry(mapIndex) : null;
            return entry != null && entry.HasScene;
        }

        // 맵 씬 이름으로 (월드, 맵) 번호를 찾는다
        public bool TryFindByScene(string sceneName, out int worldIndex, out int mapIndex)
        {
            for (worldIndex = 0; worldIndex < WorldCount; worldIndex++)
            {
                MapRegistry world = _worlds[worldIndex];
                mapIndex = world != null ? world.FindMapIndex(sceneName) : -1;
                if (mapIndex >= 0) return true;
            }

            worldIndex = -1;
            mapIndex = -1;
            return false;
        }

        // 같은 월드에 다음 맵이 있는지 반환한다
        public bool HasNextMap(int worldIndex, int mapIndex)
        {
            return mapIndex + 1 < GetMapCount(worldIndex);
        }
    }
}