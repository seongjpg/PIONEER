using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public class ToggleBlockObject : GridObject
    {
        public int switchIndex = 1;
        public SpriteRenderer _renderer;
        public Collider2D _collider;
        public Sprite _onSprite;
        public Sprite _offSprite;
        public bool _isOn = true;

        public bool IsOn => _isOn;
        public override bool IsSolid => _isOn;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            RefreshVisual();
        }

        public bool TrySetOn(bool isOn)
        {
            bool changed = _isOn != isOn;
            _isOn = isOn;
            RefreshVisual();
            if (changed) _objectSound?.PlayInteractionSound();
            return true;
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            return _isOn ? BallMovement.Straight(current.Direction * -1) : current;
            // isOn 켜져있으면 튕기고 아니면 통과
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is SwitchObject switchObject && switchObject.index == switchIndex) TrySetOn(switchObject.IsOn);
            // sender가 SwitchObject면 상태 변경
        }

        private void RefreshVisual()
        {
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_renderer == null) _renderer = GetComponentInChildren<SpriteRenderer>();

            if (_collider != null) _collider.enabled = _isOn;
            if (_renderer != null) _renderer.sprite = _isOn ? _onSprite : _offSprite;
        }
    }
}
