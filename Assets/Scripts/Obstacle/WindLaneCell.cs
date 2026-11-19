using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.Templet
{
    [RequireComponent(typeof(BoxCollider2D))]
    public class WindLaneCell : MonoBehaviour, IBallMovementChanger
    {
        private WindObject _body;
        private Vector3Int _cell;

        public Vector3Int Cell => _cell;
        public bool IsSolid => false;

        public void Setup(WindObject body, Vector3Int cell)
        {
            _body = body;
            _cell = cell;
        }

        public BallMovement CreateMovement(BallMovement current)
        {
            if (!CanPush(current)) return current;

            _body.PlayPushSound();
            return BallMovement.TemporaryMove(_body.Direction, 1);
        }

        private bool CanPush(BallMovement current)
        {
            Vector2Int wind = _body.Direction;
            bool parallel = current.Direction == wind || current.Direction == wind * -1;
            return !parallel && !current.IsTemporary && _body.HasLaneAt(_cell + (Vector3Int)wind);
        }
    }
}
