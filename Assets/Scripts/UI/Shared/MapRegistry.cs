// 역할: 한 월드에 속한 맵들의 ID, 맵 씬, 스폰 좌표 목록을 담는다.
// 의존: MapEntry
// 비고: 월드 1개당 에셋 1개를 만들고 MapContainer 목록에 등록한다. 에디터에서 값이 바뀌면 각 맵의 씬 이름을 씬 에셋과 맞춘다.
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.UI
{
    // 한 월드의 맵 목록 SO
    [CreateAssetMenu(menuName = "Pioneer/Map Registry")]
    public class MapRegistry : ScriptableObject
    {
        [SerializeField] private string _worldName;
        [SerializeField] private List<MapEntry> _maps;

        public string WorldName => _worldName;
        public int MapCount => _maps != null ? _maps.Count : 0;

        // 맵 번호로 맵 정보를 반환한다
        public MapEntry GetEntry(int mapIndex)
        {
            return mapIndex >= 0 && mapIndex < MapCount ? _maps[mapIndex] : null;
        }

        // 씬 이름으로 맵 번호를 찾는다 (없으면 -1)
        public int FindMapIndex(string sceneName)
        {
            for (int i = 0; i < MapCount; i++)
            {
                if (_maps[i] != null && _maps[i].MapSceneName == sceneName) return i;
            }
            return -1;
        }

#if UNITY_EDITOR
        // 인스펙터 변경 시 씬 에셋 이름을 씬 이름에 반영한다
        private void OnValidate()
        {
            for (int i = 0; i < MapCount; i++)
            {
                if (_maps[i] != null) _maps[i].SyncSceneName();
            }
        }
#endif
    }
}