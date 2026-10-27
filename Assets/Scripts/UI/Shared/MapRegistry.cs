// 역할: 한 월드에 속한 맵들의 프리팹과 스폰 좌표 목록을 담는다.
// 의존: MapEntry
// 비고: 월드 1개당 에셋 1개를 만들고 MapContainer 목록에 등록한다.
using System;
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

        // 맵 번호로 맵 엔트리를 반환한다
        public MapEntry GetEntry(int mapIndex)
        {
            return mapIndex >= 0 && mapIndex < MapCount ? _maps[mapIndex] : null;
        }
    }
}