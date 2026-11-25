// 역할: 플레이어가 놓은 오브젝트를 한 단계 회전하는 명령이다.
// 의존: IPlacementCommand(구현), MapRoot(Objects)
// 비고: 칸이 플레이어 배치 칸인지, 오브젝트가 회전 가능한지는 MapRoot.TryRotate가 검사한다. 이력은 보관하지 않는다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 회전 명령
    public class RotateCommand : IPlacementCommand
    {
        private readonly Vector3Int _cell;
        private int _previousState;
        private bool _hasPrevious;

        // 회전할 칸을 받는다
        public RotateCommand(Vector3Int cell)
        {
            _cell = cell;
        }

        // 회전 전 상태를 기억하고 한 단계 회전한다
        public bool Execute(MapRoot map)
        {
            _hasPrevious = map.TryGetRotation(_cell, out _previousState);
            return map.TryRotate(_cell);
        }

        // 기억한 회전 상태로 되돌린다
        public void Undo(MapRoot map)
        {
            if (_hasPrevious) map.TrySetRotation(_cell, _previousState);
        }
    }
}
