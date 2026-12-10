// 역할: 공 방향 전환 오브젝트, 공의 방향을 90도로 전환시킨다.
// 의존: GridObject(상속)
// 비고: isSlash == true가 / 모양이다(예전 이름 clockwise). 방향은 고정이며, 두 방향은 Reflector90·Reflector90Back 에셋으로 따로 둔다.

using UnityEngine;
using UnityEngine.Serialization;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    // 90도 방향 전환 판
    public class Rotate90Object : GridObject
    {
        [SerializeField, FormerlySerializedAs("clockwise")] private bool isSlash = true;
        private ObjectSound objectSound;

        internal override bool BlocksLaser => true;

        // 소리 컴포넌트를 찾는다
        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        // 공을 판 모양(/ 또는 \)대로 반사한다
        public override BallMovement CreateMovement(BallMovement current)
        {   
            objectSound.PlayInteractionSound();
            
            return Reflect(current.Direction, isSlash);
        }

        // 공의 방향을 / 또는 \ 판에 맞춰 꺾는다
        internal static BallMovement Reflect(Vector2Int direction, bool isSlash)
        {
            var reflected = new Vector2Int(direction.y, direction.x);
            return BallMovement.Straight(isSlash ? reflected : -reflected);
        }
    }
}
