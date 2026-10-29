// 역할: 플레이어가 놓은 오브젝트 하나를 걷는 명령이다.
// 의존: IPlacementCommand(구현), MapRoot·PlaceableTile(Objects)
// 비고: 디자이너가 칠한 칸은 MapRoot.TryRemove가 거부한다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 제거 명령
    public class RemoveCommand : IPlacementCommand
    {
        private readonly Vector3Int _cell;
        private PlaceableTile _removedTile;

        // 걷을 칸을 받는다
        public RemoveCommand(Vector3Int cell)
        {
            _cell = cell;
        }

        // 맵에서 오브젝트를 걷고 무엇이었는지 기억한다
        public bool Execute(MapRoot map)
        {
            return map.TryRemove(_cell, out _removedTile);
        }

        // 걷은 오브젝트를 같은 칸에 다시 놓는다
        public void Undo(MapRoot map)
        {
            if (_removedTile != null) map.TryPlace(_removedTile, _cell);
        }
    }
}