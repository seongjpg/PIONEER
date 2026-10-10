// 역할: (월드, 맵) 쌍으로 맵을 생성하고, 공을 스폰 좌표로 옮기고, 카메라를 맞춘다.
// 의존: GameManager(MapContainer 조회), MapContainer·MapEntry, MapRoot(Objects), BallController(Ball), CameraController
// 비고: InGame 씬 전용이며, 다음 맵 이동은 씬 재로드 없이 맵만 교체한다.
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

        private MapContainer _mapContainer;
        private MapRoot _currentMap;

        public event Action<MapRoot> MapLoaded;

        public MapRoot CurrentMap => _currentMap;
        public int CurrentWorld { get; private set; }
        public int CurrentMapIndex { get; private set; }

        // GameManager에서 MapContainer 참조 캐싱
        private void Awake() { }

        // 해당 (월드, 맵)의 프리팹을 생성하고 공·카메라를 배치한다
        public void LoadMap(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 같은 월드의 다음 맵으로 교체한다
        public void LoadNextMap() => throw new NotImplementedException();

        // 현재 맵 다음에 같은 월드의 맵이 있는지 반환한다
        public bool HasNextMap() => throw new NotImplementedException();

        // 현재 맵을 제거한다
        private void UnloadCurrentMap() => throw new NotImplementedException();

        // 스폰 칸 좌표로 공을 옮긴다
        private void PlaceBall(MapRoot map, Vector3Int spawnCell) => throw new NotImplementedException();
    }
}
