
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
        public bool _isOn;

        private bool _savedIsOn;

        public bool IsOn => _isOn;
        public override bool IsSolid => !_isOn;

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
            return IsSolid ? BallMovement.Straight(current.Direction * -1) : current;
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is SwitchObject switchObject && switchObject.index == switchIndex) TrySetOn(switchObject.IsOn);
            // sender가 SwitchObject면 상태 변경
        }

        // 런 시작 전 켜짐 여부를 저장한다
        public override void SaveRunState()
        {
            _savedIsOn = _isOn;
        }

        // 런 종료 후 저장한 켜짐 여부로 되돌린다
        public override void RestoreRunState()
        {
            TrySetOn(_savedIsOn);
        }

        private void RefreshVisual()
        {
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_renderer == null) _renderer = GetComponentInChildren<SpriteRenderer>();

            if (_collider != null) _collider.enabled = IsSolid;
            if (_renderer != null) _renderer.sprite = _isOn ? _onSprite : _offSprite;
        }
    }
}