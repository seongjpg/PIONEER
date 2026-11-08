using Pioneer.Ball;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    public class RotateReflector : GridObject
    {
        [SerializeField] private Transform _visual;

        [SerializeField, InspectorName("Slash Orientation (/)")]
        [Tooltip("체크하면 / 방향, 해제하면 역슬래시 방향입니다.")]
        private bool _isSlash;
        private bool _savedIsSlash;
        private Quaternion _savedVisualRotation;
        private ObjectSound objectSound;

        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        public override BallMovement CreateMovement(BallMovement current)
        {   
            objectSound.PlayInteractionSound();
            
            BallMovement reflected = Rotate90Object.Reflect(current.Direction, _isSlash);
            _isSlash = !_isSlash;
            _visual.Rotate(0f, 0f, -90f);
            return reflected;
        }

        public override void SaveRunState()
        {
            _savedIsSlash = _isSlash;
            _savedVisualRotation = _visual.localRotation;
        }

        public override void RestoreRunState()
        {
            _isSlash = _savedIsSlash;
            _visual.localRotation = _savedVisualRotation;
        }
    }
}
