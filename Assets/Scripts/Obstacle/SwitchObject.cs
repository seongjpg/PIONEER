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

        private void RefreshVisual()
        {
            switchRenderer.sprite = _isOn ? onSprite : offSprite;
        }
    }
}
