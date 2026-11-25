// 역할: 공이 칠 때마다 / 와 \ 가 뒤집히는 반사판. 편집 중 회전(IRotatable)으로도 같은 방식으로 뒤집는다.
// 의존: GridObject(상속), IRotatable, Rotate90Object.Reflect
// 비고: 공에 맞아 뒤집힐 때와 편집 회전이 같은 Flip을 쓴다. 런 직전에 저장하므로 편집 중 회전한 모양이 런 시작 모양이 된다.
using Pioneer.Ball;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    // 뒤집히는 반사판
    public class RotateReflector : GridObject, IRotatable
    {
        [SerializeField] private Transform _visual;

        [SerializeField, InspectorName("Slash Orientation (/)")]
        [Tooltip("체크하면 / 방향, 해제하면 역슬래시 방향입니다.")]
        private bool _isSlash;
        private bool _savedIsSlash;
        private Quaternion _savedVisualRotation;
        private ObjectSound objectSound;

        public bool CanRotate => true;
        public int RotationState => _isSlash ? 1 : 0;

        // 소리 컴포넌트를 찾는다
        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        // 공을 반사한 뒤 모양을 뒤집는다
        public override BallMovement CreateMovement(BallMovement current)
        {   
            objectSound.PlayInteractionSound();
            
            BallMovement reflected = Rotate90Object.Reflect(current.Direction, _isSlash);
            Flip();
            return reflected;
        }

        // 편집 중 / 와 \ 를 바꾼다
        public void Rotate()
        {
            Flip();
        }

        // 저장된 상태(1 = /, 0 = \)와 다르면 모양을 바꾼다
        public void ApplyRotationState(int state)
        {
            if ((state == 1) != _isSlash) Flip();
        }

        // 런 시작 전 모양을 저장한다
        public override void SaveRunState()
        {
            _savedIsSlash = _isSlash;
            _savedVisualRotation = _visual.localRotation;
        }

        // 런 종료 후 모양을 되돌린다
        public override void RestoreRunState()
        {
            _isSlash = _savedIsSlash;
            _visual.localRotation = _savedVisualRotation;
        }

        // 값과 모양을 함께 뒤집는다
        private void Flip()
        {
            _isSlash = !_isSlash;
            _visual.Rotate(0f, 0f, -90f);
        }
    }
}
