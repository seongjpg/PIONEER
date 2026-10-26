// 역할: 플레이어가 놓은 오브젝트를 다른 빈 칸으로 옮기는 명령이다.
// 의존: IPlacementCommand(구현), MapRoot(Objects)
// 비고: 출발 칸이 플레이어 배치 칸인지, 도착 칸이 비었는지는 MapRoot.TryMove가 검사한다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 이동 명령
    public class MoveCommand : IPlacementCommand
    {
        private readonly Vector3Int _fromCell;
        private readonly Vector3Int _toCell;

        // 출발 칸과 도착 칸을 받는다
        public MoveCommand(Vector3Int fromCell, Vector3Int toCell)
        {
            _fromCell = fromCell;
            _toCell = toCell;
        }

        // 오브젝트를 도착 칸으로 옮긴다
        public bool Execute(MapRoot map)
        {
            return map.TryMove(_fromCell, _toCell);
        }

        // 오브젝트를 출발 칸으로 되돌린다
        public void Undo(MapRoot map)
        {
            map.TryMove(_toCell, _fromCell);
        }
    }
}