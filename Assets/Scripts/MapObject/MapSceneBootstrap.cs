// 역할: 에디터에서 맵 씬만 연 채로 Play하면 InGame 씬을 Additive로 불러와 바로 플레이테스트할 수 있게 한다.
// 의존: InGameManager(UI), MapRoot(Objects)
// 비고: 에디터 전용이며 빌드에는 포함되지 않는다. 이후 MapLoader가 열린 맵 씬을 씬 이름으로 찾아 그 맵으로 시작한다.
#if UNITY_EDITOR
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pioneer.Test
{
    // 맵 씬 단독 Play용 InGame 씬 자동 로드
    public static class MapSceneBootstrap
    {
        private const string InGameSceneName = "InGame";

        // 첫 씬 로드 후 InGameManager가 없고 MapRoot가 있으면 InGame 씬을 덧붙인다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LoadInGameIfMapSceneOnly()
        {
            if (Object.FindObjectsByType<InGameManager>(FindObjectsSortMode.None).Length > 0) return;
            if (Object.FindObjectsByType<MapRoot>(FindObjectsSortMode.None).Length == 0) return;

            Scene activeScene = SceneManager.GetActiveScene();

            // 이 플레이테스트는 자체 공·카메라·조작을 쓴다.
            SfxPlaytestDriver sfxDriver = Object.FindFirstObjectByType<SfxPlaytestDriver>();
            if (sfxDriver != null && sfxDriver.gameObject.scene == activeScene) return;
            ShootingBlockPlaytestDriver shootingDriver = Object.FindFirstObjectByType<ShootingBlockPlaytestDriver>();
            if (shootingDriver != null && shootingDriver.gameObject.scene == activeScene) return;

            if (SceneManager.LoadSceneAsync(InGameSceneName, LoadSceneMode.Additive) == null)
            {
                Debug.LogError($"[MapSceneBootstrap] '{InGameSceneName}' 씬을 불러오지 못했습니다. Build Settings 등록을 확인하세요.");
            }
        }
    }
}
#endif
