// 역할: 공 방향 전환 오브젝트, 공의 방향을 90도로 전환시킨다.
// 의존: GridObject(상속), BallMovement
// 템플릿 스크립트 입니다.

using UnityEngine;
using Pioneer.Ball;
using Pioneer.Objects;

namespace Pioneer.Templet
{
    // 90도 방향 전환 판
    public class Rotate90Object : GridObject
    {
        [SerializeField] private bool clockwise = true;

        public override bool IsSolid => true;

        public override BallMovement CreateMovement(BallMovement current){
            var direction = current.Direction;

            if (clockwise){
                // 시계 방향 90도
                return BallMovement.Straight(
                    new(direction.y, -direction.x)
                );
            }
            else
            {
                // 반시계 방향 90도
                return BallMovement.Straight(
                    new(-direction.y, direction.x)
                );
            }
        }
    }
}
