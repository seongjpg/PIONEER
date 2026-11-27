// 역할: 공의 출발 방향을 바꾸는 명령이다. 정한 방향으로 바꾸거나, 방향을 주지 않으면 시계 방향으로 90도 돌린다.
// 의존: IPlacementCommand(구현), InGameManager, MapRoot(Objects)
// 맵이 아닌 InGameManager의 출발 방향을 바꾸므로 map 매개변수는 쓰지 않는다. PlacementController가 공 방향 화살표와 공 스와이프에 실행한다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 출발 방향 변경 명령
    public class SetDirectionCommand : IPlacementCommand
    {
        private readonly InGameManager _manager;
        // 바꿀 방향 (null이면 시계 방향 90도 회전)
        private readonly Vector2Int? _direction;
        private Vector2Int _previousDirection;

        // 방향을 시계 방향으로 돌릴 InGameManager를 받는다
        public SetDirectionCommand(InGameManager manager)
        {
            _manager = manager;
        }

        // 방향을 direction(상하좌우 단위 벡터)으로 바꿀 InGameManager를 받는다
        public SetDirectionCommand(InGameManager manager, Vector2Int direction)
        {
            _manager = manager;
            _direction = direction;
        }

        // 출발 방향을 바꾼다. 바뀌었으면 true
        public bool Execute(MapRoot map)
        {
            _previousDirection = _manager.StartDirection;
            _manager.SetStartDirection(_direction ?? RotateClockwise(_previousDirection));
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
