// 역할: (월드, 맵) 쌍으로 맵을 생성하고, 공을 스폰 좌표로 옮기고, 카메라를 맞춘다.
// 의존: GameManager(MapContainer 조회), MapContainer·MapEntry, MapRoot(Objects), BallController(Ball), CameraController
// GameManager가 없는 현재 상황에 대응하는 임시스크립트. 인스펙터의 대체 MapContainer를 쓰며, 공은 씬에 미리 둔 오브젝트를 참조한다.
using System;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵 생성·교체와 공·카메라 초기 배치
    public class MapLoader : MonoBehaviour
    {
        [SerializeField] private Transform _mapParent;
        [SerializeField] private BallController _ball;
        [SerializeField] private CameraController _cameraController;
        [SerializeField] private MapContainer _fallbackContainer;

        private MapContainer _mapContainer;
        private MapRoot _currentMap;

        public event Action<MapRoot> MapLoaded;

        public MapRoot CurrentMap => _currentMap;
        public int CurrentWorld { get; private set; }
        public int CurrentMapIndex { get; private set; }

        // GameManager에서 MapContainer 참조 캐싱 (없으면 fallbackContainer 참조), 공 참조 검사
        private void Awake()
        {
            GameManager gameManager = GameManager.Instance;
            _mapContainer = gameManager != null && gameManager.MapContainer != null
                ? gameManager.MapContainer
                : _fallbackContainer;

            // 공 오브젝트는 씬에 없으면 Awake가 제때 돌지 않으므로 씬 오브젝트만 허용.
            if (_ball == null || !_ball.gameObject.scene.IsValid())
            {
                Debug.LogError("[MapLoader] Ball에는 씬에 배치된 공 오브젝트를 연결해야 함.");
            }
        }

        // 해당 (월드, 맵)의 프리팹을 생성하고 공·카메라를 배치한다
        public void LoadMap(int worldIndex, int mapIndex)
        {
            if (_mapContainer == null || !_mapContainer.TryGetEntry(worldIndex, mapIndex, out MapEntry entry))
            {
                Debug.LogError($"[MapLoader] 맵 ({worldIndex}, {mapIndex})을 찾지 못함.");
                return;
            }

            UnloadCurrentMap();
            _currentMap = Instantiate(entry.MapPrefab, _mapParent);
            CurrentWorld = worldIndex;
            CurrentMapIndex = mapIndex;

            _currentMap.MapGrid.SetSpawnCell(entry.SpawnCell);
            PlaceBall(_currentMap);
            if (_cameraController != null) _cameraController.FocusOn(_currentMap.GetWorldBounds());
            MapLoaded?.Invoke(_currentMap);
        }

        // 같은 월드의 다음 맵으로 교체한다
        public void LoadNextMap()
        {
            if (HasNextMap()) LoadMap(CurrentWorld, CurrentMapIndex + 1);
        }

        // 현재 맵 다음에 같은 월드의 맵이 있는지 반환한다
        public bool HasNextMap()
        {
            return _mapContainer != null && _mapContainer.HasNextMap(CurrentWorld, CurrentMapIndex);
        }

        // 현재 맵을 제거한다
        private void UnloadCurrentMap()
        {
            if (_currentMap == null) return;
            Destroy(_currentMap.gameObject);
            _currentMap = null;
        }

        // MapGrid의 스폰 칸으로 공을 옮긴다
        private void PlaceBall(MapRoot map)
        {
            if (_ball != null) _ball.SetSpawn(map.MapGrid, map.MapGrid.SpawnCell);
        }
    }
}