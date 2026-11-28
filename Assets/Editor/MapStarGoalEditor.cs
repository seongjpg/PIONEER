using Pioneer.Objects;
using Pioneer.Templet;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Editor
{
    [CustomEditor(typeof(MapStarGoal))]
    public sealed class MapStarGoalEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var goal = (MapStarGoal)target;
            var map = goal.GetComponent<MapRoot>();
            if (map == null)
            {
                EditorGUILayout.HelpBox("MapRoot와 같은 오브젝트에 부착하세요.", MessageType.Warning);
                return;
            }
            if (Application.isPlaying) return;
            int count = CountStars(map);
            EditorGUILayout.HelpBox($"배치된 별: {count}개 / 클리어 목표: {goal.RequiredStarCount}개",
                count < goal.RequiredStarCount ? MessageType.Warning : MessageType.Info);
            if (count < goal.RequiredStarCount)
                EditorGUILayout.HelpBox("목표가 맵의 별 개수보다 큽니다. 별 배치 또는 목표 개수를 확인하세요.", MessageType.Warning);
        }

        // 편집 모드에서는 ObjectTile의 프리팹이 생성되지 않으므로 타일과 수동 배치 별을 함께 센다.
        public static int CountStars(MapRoot map)
        {
            int count = map.GetComponentsInChildren<StarObject>(true).Length;
            using var data = new SerializedObject(map);
            var tilemap = data.FindProperty("_objectTilemap").objectReferenceValue as Tilemap;
            if (tilemap == null) return count;
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile<ObjectTile>(cell);
                if (tile != null && tile.ObjectPrefab != null && tilemap.GetInstantiatedObject(cell) == null)
                    count += tile.ObjectPrefab.GetComponentsInChildren<StarObject>(true).Length;
            }
            return count;
        }

        [MenuItem("Pioneer/Validate Map Star Goals (Open Scenes)")]
        public static void ValidateOpenMaps()
        {
            foreach (var map in Object.FindObjectsByType<MapRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!map.TryGetComponent<MapStarGoal>(out var goal))
                    Debug.LogWarning($"{map.name}: MapStarGoal을 추가하세요.", map);
                else if (!Application.isPlaying && CountStars(map) < goal.RequiredStarCount)
                    Debug.LogWarning($"{map.name}: 별 개수보다 목표({goal.RequiredStarCount})가 큽니다.", goal);
            }
        }
    }
}
