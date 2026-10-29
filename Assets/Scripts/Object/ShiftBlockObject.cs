using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.Objects
{
    public class ShiftBlockObject : GridObject
    {
        public int switchIndex = 1;
        public Vector2Int _direction = Vector2Int.right;
        public SpriteRenderer _arrowRenderer;
        public Sprite _upSprite;
        public Sprite _downSprite;
        public Sprite _leftSprite;
        public Sprite _rightSprite;

        private Vector3Int _homeCell;
        private bool _hasHomeCell;
        private bool _isOn;

        public bool IsOn => _isOn;
        public override bool IsSolid => true;

        private void Awake()
        {
            RefreshArrow();
        }

        public bool TrySetOn(bool isOn)
        {
            if (!_hasHomeCell)
            {
                _homeCell = Cell;
                _hasHomeCell = true;
            }

            _isOn = isOn;
            RefreshArrow();

            Vector3Int target = isOn ? _homeCell + (Vector3Int)_direction : _homeCell;
            if (Cell == target) return true;

            foreach (GridObject other in Map.GetComponentsInChildren<GridObject>())
            {
                if (other != this && other.IsSolid && other.Cell == target) return false;
            }
            
            Initialize(Map, target, IsPlacedByPlayer);
            return true;
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            return BallMovement.Straight(current.Direction * -1);
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is SwitchObject switchObject && switchObject.index == switchIndex) TrySetOn(switchObject.IsOn);
        }

        private void RefreshArrow()
        {
            if (_direction == Vector2Int.up) _arrowRenderer.sprite = _upSprite;
            else if (_direction == Vector2Int.down) _arrowRenderer.sprite = _downSprite;
            else if (_direction == Vector2Int.left) _arrowRenderer.sprite = _leftSprite;
            else if (_direction == Vector2Int.right) _arrowRenderer.sprite = _rightSprite;

            Color color = _arrowRenderer.color;
            color.a = _isOn ? 1f : 0.3f;
            _arrowRenderer.color = color;
        }
    }
}
