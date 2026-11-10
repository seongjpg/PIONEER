// 역할: 클리어한 맵의 ID 목록을 담는다.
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
        internal bool HasMapList => _clearedMapIds != null;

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
    }
}
