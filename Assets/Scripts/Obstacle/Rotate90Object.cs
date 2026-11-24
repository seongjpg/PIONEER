// 역할: 공 방향 전환 오브젝트, 공의 방향을 90도로 전환시킨다. 편집 중 회전(IRotatable)으로 / 와 \ 를 바꾼다.
// 의존: GridObject(상속), IRotatable
// 비고: isSlash == true가 / 모양이다(예전 이름 clockwise). 회전하면 _visual(비어 있으면 이 오브젝트)을 Z축 90° 돌린다.
//       3D 모델(MapArt)은 이 오브젝트 아래에 붙으므로 함께 돈다. Back 에셋은 같은 모양을 90° 돌린 것이라 프리팹을 고칠 필요가 없다.

using UnityEngine;
using UnityEngine.Serialization;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    // 90도 방향 전환 판
    public class Rotate90Object : GridObject, IRotatable
    {
        // 편집 회전 한 번에 모양을 돌리는 각도 (Back 에셋의 모델 각도 차이와 같다)
        private const float TurnAngle = 90f;

        [SerializeField, FormerlySerializedAs("clockwise")] private bool isSlash = true;
        [SerializeField] private Transform _visual;
        private ObjectSound objectSound;

        public bool CanRotate => true;
        public int RotationState => isSlash ? 1 : 0;

        // 소리 컴포넌트를 찾는다
        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        // 공을 현재 모양(/ 또는 \)대로 반사한다
        public override BallMovement CreateMovement(BallMovement current)
        {   
            objectSound.PlayInteractionSound();
            
            return Reflect(current.Direction, isSlash);
        }

        // 편집 중 / 와 \ 를 바꾼다
        public void Rotate()
        {
            Flip();
        }

        // 저장된 상태(1 = /, 0 = \)와 다르면 모양을 바꾼다
        public void ApplyRotationState(int state)
        {
            if ((state == 1) != isSlash) Flip();
        }

        // 공의 방향을 / 또는 \ 판에 맞춰 꺾는다
        internal static BallMovement Reflect(Vector2Int direction, bool isSlash)
        {
            var reflected = new Vector2Int(direction.y, direction.x);
            return BallMovement.Straight(isSlash ? reflected : -reflected);
        }

        // 값과 모양을 함께 뒤집는다
        private void Flip()
        {
            isSlash = !isSlash;
            Transform visual = _visual != null ? _visual : transform;
            visual.Rotate(0f, 0f, TurnAngle);
        }
    }
}
