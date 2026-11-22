// 역할: 클리어한 맵의 ID 목록과 마지막으로 플레이한 맵의 ID를 담는다.
// 맵 순서가 바뀌어도 기록이 유지되도록 (월드, 맵) 번호가 아닌 MapEntry의 맵 ID로 기록하는 직렬화 가능한 순수 클래스다.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.Data
{
    // 맵별 클리어 여부 기록
    [Serializable]
    public class ProgressData
    {
        [SerializeField] private List<string> _clearedMapIds = new List<string>();
        // 마지막으로 플레이한 맵. 월드 선택 화면에 처음 보여 줄 월드를 정한다 (예전 저장 파일에는 없어 비어 있을 수 있다)
        [SerializeField] private string _lastPlayedMapId;
        internal bool HasMapList => _clearedMapIds != null;
        public string LastPlayedMapId => _lastPlayedMapId;

        // 해당 맵의 클리어 여부를 반환한다
        public bool IsCleared(string mapId)
        {
            return !string.IsNullOrEmpty(mapId) && _clearedMapIds.Contains(mapId);
        }

        // 해당 맵을 클리어로 기록한다 (이미 있으면 그대로)
        public void MarkCleared(string mapId)
        {
            if (!string.IsNullOrEmpty(mapId) && !_clearedMapIds.Contains(mapId)) _clearedMapIds.Add(mapId);
        }

        // 마지막으로 플레이한 맵을 기록한다. 바뀌었으면 true
        public bool SetLastPlayed(string mapId)
        {
            if (string.IsNullOrEmpty(mapId) || mapId == _lastPlayedMapId) return false;
            _lastPlayedMapId = mapId;
            return true;
        }
    }
}
