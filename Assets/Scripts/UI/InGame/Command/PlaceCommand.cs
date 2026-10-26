// 역할: 배치 오브젝트 하나를 빈 칸에 놓는 명령이다.
// 의존: IPlacementCommand(구현), MapRoot·PlaceableTile(Objects)
// 비고: 수량 차감과 칸 검사는 MapRoot.TryPlace가 맡는다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 배치 명령
    public class PlaceCommand : IPlacementCommand
    {
        private readonly PlaceableTile _tile;
        private readonly Vector3Int _cell;

        // 놓을 타일과 칸을 받는다
        public PlaceCommand(PlaceableTile tile, Vector3Int cell)
        {
            _tile = tile;
            _cell = cell;
        }

        // 맵에 오브젝트를 놓는다
        public bool Execute(MapRoot map)
        {
            return map.TryPlace(_tile, _cell);
        }

        // 놓은 오브젝트를 다시 걷는다
        public void Undo(MapRoot map)
        {
            map.TryRemove(_cell, out _);
        }
    }
}