using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.Objects
{
    public class SwitchObject : GridObject
    {
        public int index = 1;
        public SpriteRenderer switchRenderer;
        public Sprite onSprite;
        public Sprite offSprite;

        public bool _isOn;

        public bool IsOn => _isOn;

        private void Awake()
        {
            RefreshVisual();
        }

        public override void ApplyState(BallModel model)
        {
            _isOn = !_isOn;
            RefreshVisual();
            if (Map != null) ShiftBlockObject.ResolveSwitchMoves(Map, this);
            SendSignal();
            Debug.Log("스위치 on");
        }

        private void RefreshVisual()
        {
            switchRenderer.sprite = _isOn ? onSprite : offSprite;
        }
    }
}
