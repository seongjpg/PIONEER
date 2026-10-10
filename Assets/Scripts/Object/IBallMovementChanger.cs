// 역할: 공과 닿았을 때 공이 따를 이동 방식과, 공을 막아 앞 칸에서 이동을 바꾸게 하는지를 정하는 계약이다.
// 의존: BallMovement
// 모든 GridObject가 현재 인터페이스를 구현하며, BallController가 정렬 후 호출한다.

using Pioneer.Ball;

namespace Pioneer.Objects
{
    // 공 이동 방식 교체 계약
    public interface IBallMovementChanger
    {
        // 공을 막는지 반환한다 (true면 공은 앞 칸 중앙에서 이동이 바뀐다)
        bool IsSolid { get; }

        // 현재 이동을 받아 새 이동 방식을 반환한다
        BallMovement CreateMovement(BallMovement current);
    }
}
