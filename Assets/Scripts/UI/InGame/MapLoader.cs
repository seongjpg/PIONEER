// 역할: (월드, 맵) 쌍의 맵 씬을 InGame 씬에 Additive로 불러오고 교체하며, 공을 스폰 좌표로 옮기고 카메라를 맞춘다.
// 의존: GameManager(MapContainer 조회), MapContainer·MapEntry, MapRoot(Objects), BallController(Ball), CameraController
// 비고: 씬 간 인스펙터 참조가 안 되므로 MapRoot는 로드한 씬의 루트에서 찾는다. 맵 씬이 이미 열려 있으면 다시 불러오지 않고 그 씬을 쓴다.
using System;
using System.Collections;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.ReverseBall;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pioneer.UI
{
    // 맵 씬 로드·교체와 공·카메라 초기 배치
    public class MapLoader : MonoBehaviour
    {
        [SerializeField] private BallController _ball;
        [SerializeField] private CameraController _cameraController;
        [SerializeField] private MapContainer _fallbackContainer;

        private MapContainer _mapContainer;
        private MapRoot _currentMap;
        private Scene _currentScene;
        private bool _hasCurrentScene;

        public event Action<MapRoot> MapLoaded;

        public MapRoot CurrentMap => _currentMap;
        public int CurrentWorld { get; private set; }
        public int CurrentMapIndex { get; private set; }
        public bool IsLoading { get; private set; }

        // GameManager에서 MapContainer 참조 캐싱 (없으면 대체 에셋), 공 참조 검사
        private void Awake()
        {
            GameManager gameManager = GameManager.Instance;
            _mapContainer = gameManager != null && gameManager.MapContainer != null
                ? gameManager.MapContainer
                : _fallbackContainer;

            // 프리팹 에셋은 씬에 없어 Awake가 돌지 않으므로 씬 오브젝트만 허용한다
            if (_ball == null || !_ball.gameObject.scene.IsValid())
            {
                Debug.LogError("[MapLoader] Ball에는 씬에 배치된 공 오브젝트를 연결해야 합니다. (프리팹 에셋 연결 불가)");
            }
        }

        // 이미 열린 맵 씬이 있으면 그 맵을, 없으면 (월드, 맵)을 불러온다
        public void LoadInitialMap(int worldIndex, int mapIndex)
        {
            if (IsLoading) return;

            if (TryFindOpenMapScene(out Scene openScene, out int openWorld, out int openMap) &&
                _mapContainer.TryGetEntry(openWorld, openMap, out MapEntry entry))
            {
                BindMap(openScene, openWorld, openMap, entry);
                return;
            }

            LoadMap(worldIndex, mapIndex);
        }

        // 해당 (월드, 맵)의 맵 씬으로 교체한다
        public void LoadMap(int worldIndex, int mapIndex)
        {
            if (IsLoading) return;
            if (_mapContainer == null || !_mapContainer.TryGetEntry(worldIndex, mapIndex, out MapEntry entry))
            {
                Debug.LogError($"[MapLoader] 맵 ({worldIndex}, {mapIndex})을 찾지 못함");
                return;
            }

            StartCoroutine(LoadRoutine(worldIndex, mapIndex, entry));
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

        // 이전 맵 씬을 내리고 새 맵 씬을 올린 뒤 맵을 연결한다
        private IEnumerator LoadRoutine(int worldIndex, int mapIndex, MapEntry entry)
        {
            IsLoading = true;

            if (_hasCurrentScene)
            {
                _currentMap = null;
                _hasCurrentScene = false;
                AsyncOperation unload = SceneManager.UnloadSceneAsync(_currentScene);
                if (unload != null) yield return unload;
            }

            Scene scene = SceneManager.GetSceneByName(entry.MapSceneName);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(entry.MapSceneName, LoadSceneMode.Additive);
                if (load == null)
                {
                    Debug.LogError($"[MapLoader] 맵 씬 '{entry.MapSceneName}'을 불러오지 못했습니다. Build Settings 등록을 확인하세요.");
                    IsLoading = false;
                    yield break;
                }
                yield return load;
                scene = SceneManager.GetSceneByName(entry.MapSceneName);
            }

            IsLoading = false;
            BindMap(scene, worldIndex, mapIndex, entry);
        }

        // 로드한 씬에서 MapRoot를 찾아 스폰 칸·공·카메라를 맞추고 알린다
        private void BindMap(Scene scene, int worldIndex, int mapIndex, MapEntry entry)
        {
            MapRoot map = FindMapRoot(scene);
            if (map == null)
            {
                Debug.LogError($"[MapLoader] 맵 씬 '{scene.name}'에 MapRoot가 없습니다.");
                return;
            }

            _currentScene = scene;
            _hasCurrentScene = true;
            _currentMap = map;
            CurrentWorld = worldIndex;
            CurrentMapIndex = mapIndex;
            SceneManager.SetActiveScene(scene);

            _currentMap.MapGrid.SetSpawnCell(entry.SpawnCell);
            if (!_currentMap.TryGetComponent<MapStarGoal>(out _))
                Debug.LogWarning($"[MapLoader] '{scene.name}'에 MapStarGoal이 없어 기본 별 목표를 사용합니다.", _currentMap);
            if (_ball != null) _ball.Model.ConfigureStarGoal(_currentMap.RequiredStarCount);
            PlaceBall(_currentMap);
            PlaceReverseBalls(scene, _currentMap);
            if (_cameraController != null)
            {
                Quaternion? cameraRotation = entry.TryGetCameraRotation(out Quaternion rotation) ? rotation : (Quaternion?)null;
                _cameraController.FocusOn(_currentMap.MapGrid, cameraRotation);
            }
            AudioController.Current?.PlayMapBgm(entry.BgmClip);
            MapLoaded?.Invoke(_currentMap);
        }

        // 열린 맵 씬을 찾는다. 에디터의 S_ 정답 씬은 원본 맵 정보에 연결한다.
        private bool TryFindOpenMapScene(out Scene openScene, out int worldIndex, out int mapIndex)
        {
            openScene = default;
            worldIndex = -1;
            mapIndex = -1;
            if (_mapContainer == null) return false;

            Scene ownScene = gameObject.scene;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene == ownScene || !scene.isLoaded) continue;
                bool registered = _mapContainer.TryFindByScene(scene.name, out worldIndex, out mapIndex);
#if UNITY_EDITOR
                if (!registered && scene.name.StartsWith("S_", StringComparison.Ordinal))
                {
                    registered = _mapContainer.TryFindByScene(scene.name.Substring(2), out worldIndex, out mapIndex);
                }
#endif
                if (registered)
                {
                    openScene = scene;
                    return true;
                }
                if (FindMapRoot(scene) != null) Debug.LogError($"[MapLoader] 열린 맵 씬 '{scene.name}'이 MapContainer에 등록되어 있지 않습니다.");
            }
            return false;
        }

        // 씬 루트 오브젝트들에서 MapRoot를 찾는다
        private static MapRoot FindMapRoot(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                MapRoot map = roots[i].GetComponentInChildren<MapRoot>();
                if (map != null) return map;
            }
            return null;
        }

        // MapGrid의 스폰 칸으로 공을 옮긴다
        private void PlaceBall(MapRoot map)
        {
            if (_ball != null) _ball.SetSpawn(map.MapGrid, map.MapGrid.SpawnCell);
        }

        // 맵에 배치한 추종체의 위치를 스폰 칸으로 정하고 InGame 씬의 원본 공에 연결한다
        private void PlaceReverseBalls(Scene scene, MapRoot map)
        {
            if (_ball == null) return;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ReverseBallController follower in root.GetComponentsInChildren<ReverseBallController>(true))
                {
                    Vector3Int spawnCell = map.MapGrid.WorldToCell(follower.transform.position);
                    follower.SetSpawn(map.MapGrid, spawnCell);
                    BindReverseBall(follower, map);
                }
            }
        }

        // 맵 연결 후 타일이 생성한 추종체도 같은 원본에 연결한다
        public void BindReverseBall(ReverseBallController follower, MapRoot map)
        {
            if (_ball == null || map != _currentMap) return;
            follower.SetSource(_ball);
        }
    }
}