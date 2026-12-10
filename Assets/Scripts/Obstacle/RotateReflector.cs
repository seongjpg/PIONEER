// 역할: 공이 칠 때마다 / 와 \ 가 뒤집히는 반사판.
// 의존: GridObject(상속), Rotate90Object.Reflect
// 비고: 시작 방향은 RotateReflector·RotateReflectorBack 에셋으로 따로 둔다. 런 직전 모양을 저장하고 런이 끝나면 되돌린다.
using Pioneer.Ball;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    // 뒤집히는 반사판
    public class RotateReflector : GridObject
    {
        [SerializeField] private Transform _visual;

        [SerializeField, InspectorName("Slash Orientation (/)")]
        [Tooltip("체크하면 / 방향, 해제하면 역슬래시 방향입니다.")]
        private bool _isSlash;
        private bool _savedIsSlash;
        private Quaternion _savedVisualRotation;
        private ObjectSound objectSound;
        internal event System.Action<CircleCollider2D> TravellerReflected;
        internal event System.Action PoseRestored;
        internal override bool BlocksLaser => true;

        // 소리 컴포넌트를 찾는다
        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        // 공을 반사한 뒤 모양을 뒤집는다
        public override BallMovement CreateMovement(BallMovement current) => ReflectTraveller(current, null);

        internal BallMovement ReflectTraveller(BallMovement current, CircleCollider2D traveller)
        {   
            objectSound.PlayInteractionSound();
            
            BallMovement reflected = Rotate90Object.Reflect(current.Direction, _isSlash);
            Flip();
            TravellerReflected?.Invoke(traveller);
            return reflected;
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
            PoseRestored?.Invoke();
        }

        // 값과 모양을 함께 뒤집는다
        private void Flip()
        {
            _isSlash = !_isSlash;
            _visual.Rotate(0f, 0f, -90f);
        }
    }
}
