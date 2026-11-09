// 역할: 공 방향 전환 오브젝트, 공의 방향을 90도로 전환시킨다.
// 의존: GridObject(상속)
// 템플릿 스크립트 입니다.

using UnityEngine;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    // 90도 방향 전환 판
    public class Rotate90Object : GridObject
    {
        [SerializeField] private bool clockwise = true;
        private ObjectSound objectSound;

        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }
        public override BallMovement CreateMovement(BallMovement current)
        {   
            objectSound.PlayInteractionSound();
            
            return Reflect(current.Direction, clockwise);
        }

        internal static BallMovement Reflect(Vector2Int direction, bool isSlash)
        {
            var reflected = new Vector2Int(direction.y, direction.x);
            return BallMovement.Straight(isSlash ? reflected : -reflected);
        }
    }
}
