using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public class SwitchObject : GridObject
    {
        public int index = 1;
        public SpriteRenderer switchRenderer;
        public Sprite onSprite;
        public Sprite offSprite;

        private bool _isOn;
        private bool _savedIsOn;

        public bool IsOn => _isOn;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            RefreshVisual();
        }

        public override void ApplyState(BallModel model)
        {
            _isOn = !_isOn;
            RefreshVisual();
            _objectSound?.PlayInteractionSound();
            if (Map != null) ShiftBlockObject.ResolveSwitchMoves(Map, this);
            SendSignal();
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (!(sender is SwitchObject other) || other.index != index) return;

            _isOn = other.IsOn;
            RefreshVisual();
        }

        // 런 시작 전 켜짐 여부를 저장한다
        public override void SaveRunState()
        {
            _savedIsOn = _isOn;
        }

        // 런 종료 후 저장한 켜짐 여부로 되돌린다 (연결된 블록은 각자 되돌리므로 신호는 보내지 않는다)
        public override void RestoreRunState()
        {
            _isOn = _savedIsOn;
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            switchRenderer.sprite = _isOn ? onSprite : offSprite;
        }
    }
}