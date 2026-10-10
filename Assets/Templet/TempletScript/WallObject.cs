// 역할: 시범용 벽 오브젝트로, 공을 막아 앞 칸에서 반대 방향으로 튕긴다.
// 의존: GridObject(상속), BallMovement
// 템플릿 스크립트입니다.

using Pioneer.Ball;
using Pioneer.Objects;

namespace Pioneer.Templet
{
    // 시범용 벽
    public class WallObject : GridObject
    {
        public override bool IsSolid => true;

        // 들어온 방향의 반대로 영구 이동을 바꾼다
        public override BallMovement CreateMovement(BallMovement current)
        {
            return BallMovement.Straight(current.Direction * -1);
        }
    }
}
