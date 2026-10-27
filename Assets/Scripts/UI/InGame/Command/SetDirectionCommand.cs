// 역할: 공의 출발 방향을 시계 방향으로 90도 돌리는 명령이다.
// 의존: IPlacementCommand(구현), InGameManager, MapRoot(Objects)
// 맵이 아닌 InGameManager의 출발 방향을 바꾸므로 map 매개변수는 쓰지 않는다. PlacementController가 스폰 칸 탭에 실행한다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 출발 방향 회전 명령
    public class SetDirectionCommand : IPlacementCommand
    {
        private readonly InGameManager _manager;
        private Vector2Int _previousDirection;

        // 방향을 바꿀 InGameManager를 받는다
        public SetDirectionCommand(InGameManager manager)
        {
            _manager = manager;
        }

        // 출발 방향을 시계 방향으로 90도 돌린다 (아래 → 왼쪽 → 위 → 오른쪽 순서로 동작)
        public bool Execute(MapRoot map)
        {
            _previousDirection = _manager.StartDirection;
            _manager.SetStartDirection(RotateClockwise(_previousDirection));
            return _manager.StartDirection != _previousDirection;
        }

        // 이전 방향으로 되돌린다
        public void Undo(MapRoot map)
        {
            _manager.SetStartDirection(_previousDirection);
        }

        // 방향 벡터를 시계 방향으로 90도 돌린다
        private static Vector2Int RotateClockwise(Vector2Int direction)
        {
            return new Vector2Int(direction.y, -direction.x);
        }
    }
}