// 역할: 검증 창에서 고른 배치(정답·근접 실패 등)를 맵에 그대로 놓고 실제 속도로 런을 실행해 보여 준다.
// 의존: InGameManager·EditState(UI), MapRoot·PlaceableTile(Objects), ValidationSessionBase
// 비고: 에디터 전용. 검증이 아니라 보기용이라 플레이 모드를 끝내지 않는다. 정지 후에는 평소처럼 손으로 고쳐 볼 수 있다.
#if UNITY_EDITOR
using System.Collections;
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;

namespace Pioneer.Validation
{
    // 배치 재생 세션
    public class ReplaySession : ValidationSessionBase
    {
        protected override IEnumerator Body()
        {
            ExitPlayModeWhenDone = false;
            InGameManager manager = null;
            bool loaded = false;
            yield return ValidationUtil.WaitUntil(() =>
            {
                if (manager == null) manager = FindFirstObjectByType<InGameManager>();
                return manager != null && manager.MapLoader != null && manager.MapLoader.CurrentMap != null && manager.CurrentState is EditState;
            }, 20f, ok => loaded = ok);
            if (!loaded || Job.ReplayCase == null)
            {
                Debug.LogError("[MapValidator] 재생할 맵을 불러오지 못했습니다.");
                yield break;
            }

            MapRoot map = manager.MapLoader.CurrentMap;
            map.RemoveAllPlaced();
            yield return null;
            foreach (PlacementRecord placement in Job.ReplayCase.Placements)
            {
                PlaceableTile tile = FindTile(map, placement.TileName);
                if (tile == null || !map.TryPlace(tile, placement.Cell))
                    Debug.LogWarning($"[MapValidator] 배치를 재현하지 못했습니다: {placement}");
            }
            manager.SetStartDirection(DirectionNames.FromName(Job.ReplayCase.Direction));
            yield return new WaitForSecondsRealtime(0.5f);

            Debug.Log($"[MapValidator] 재생: {Job.SceneName} 경우 #{Job.ReplayCase.Index} — 출발 {Job.ReplayCase.Direction}, {Job.ReplayCase.PlacementText()}");
            manager.Run();
        }

        private static PlaceableTile FindTile(MapRoot map, string tileName)
        {
            for (int i = 0; i < map.Inventory.Slots.Count; i++)
            {
                PlaceableTile tile = map.Inventory.Slots[i].Tile;
                if (tile != null && tile.name == tileName) return tile;
            }
            return null;
        }
    }
}
#endif