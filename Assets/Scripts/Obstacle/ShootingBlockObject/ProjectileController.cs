using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Templet;
using UnityEngine;

namespace Pioneer.Objects
{
    // 발사체의 경로를 검사하고 접촉한 오브젝트의 효과를 적용한다.
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class ProjectileController : MonoBehaviour
    {
        private const int MapPaddingCells = 100;

        [SerializeField, Min(0.1f)] private float _cellsPerSecond = 7.5f;

        private Rigidbody2D _rigidbody;
        private CircleCollider2D _collider;
        private BallMovement _movement;
        private BallMovement _movementBeforeWind;
        private Vector2 _windEnd;
        private BallController _ball;
        private MapRoot _map;
        private bool _isConsumed;

        private ContactFilter2D _filter;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>();
        private readonly HashSet<Collider2D> _handledContacts = new HashSet<Collider2D>();

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();

            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.gravityScale = 0f;
            _rigidbody.useFullKinematicContacts = true;
            _collider.isTrigger = true;

            _filter = new ContactFilter2D().NoFilter();
            _filter.useTriggers = true;
        }

        public void Initialize(
            Vector2Int direction,
            BallController ball,
            MapRoot map)
        {
            _movement = BallMovement.Straight(direction);
            _ball = ball;
            _map = map;

            Physics2D.IgnoreCollision(
                _collider, ball.GetComponent<Collider2D>());
        }

        private void FixedUpdate()
        {
            if (_isConsumed) return;

            if (_ball == null || !_ball.IsRunning || _ball.IsDying)
            {
                Despawn();
                return;
            }

            Vector2 position = _rigidbody.position;
            if (IsOutsideFlightBounds(position))
            {
                Despawn();
                return;
            }

            if (_movementBeforeWind != null && (position - _windEnd).sqrMagnitude < 0.000001f)
            {
                _movement = _movementBeforeWind;
                _movementBeforeWind = null;
            }

            Vector2 direction = _movement.Direction;
            float distance = _cellsPerSecond * Time.fixedDeltaTime;
            if (_movementBeforeWind != null)
                distance = Mathf.Min(distance, Vector2.Distance(position, _windEnd));

            Vector2 nextPosition = position + direction * distance;
            bool leavesBounds = IsOutsideFlightBounds(nextPosition);
            _handledContacts.RemoveWhere(other =>
                other == null || !other.isActiveAndEnabled || _collider.Distance(other).distance > 0f);
            _hits.Clear();
            _collider.Cast(direction, _filter, _hits, distance);

            foreach (RaycastHit2D hit in _hits)
            {
                if (leavesBounds && IsOutsideFlightBounds(position + direction * hit.distance)) continue;
                if (HandleContact(hit)) return;
            }

            if (leavesBounds) Despawn();
            else _rigidbody.MovePosition(nextPosition);
        }

        private bool IsOutsideFlightBounds(Vector2 position)
        {
            if (_map == null) return false;

            MapGrid grid = _map.MapGrid;
            Vector3Int cell = grid.WorldToCell(position);
            BoundsInt bounds = grid.CellBounds;
            return cell.x < bounds.xMin - MapPaddingCells || cell.x >= bounds.xMax + MapPaddingCells ||
                   cell.y < bounds.yMin - MapPaddingCells || cell.y >= bounds.yMax + MapPaddingCells;
        }

        private bool HandleContact(RaycastHit2D hit)
        {
            Collider2D other = hit.collider;
            if (other == null || !other.isActiveAndEnabled || _handledContacts.Contains(other) ||
                other.GetComponentInParent<ProjectileController>() != null ||
                other.GetComponentInParent<BallController>() != null)
                return false;

            if (other.GetComponentInParent<LaserBeam>() != null) return Consume();

            if (other.TryGetComponent(out WindLaneCell lane))
            {
                // 바람에 밀려 들어간 칸은 같은 접촉에서 다시 바람을 적용하지 않는다.
                _handledContacts.Add(other);
                return ApplyMovement(lane.CreateMovement(_movement), lane.Cell, other);
            }

            GridObject target = other.GetComponentInParent<GridObject>();
            if (target == null) return false;

            switch (target)
            {
                case Trigger trigger:
                    if (trigger.IsOpen) return false;
                    _handledContacts.Add(other);
                    trigger.RegisterEntry(_movement.Direction);
                    if (!trigger.IsOpen) return false;
                    // 방금 활성화된 내부 오브젝트는 다음 스텝의 캐스트로 검사한다.
                    _rigidbody.MovePosition(_rigidbody.position + (Vector2)_movement.Direction * hit.distance);
                    return true;
                case StarObject star:
                    return star.TryCollect(_ball.Model) && Consume();
                case ShootingBlockObject shooter:
                    Despawn();
                    shooter.Fire(_movement.Direction, _ball);
                    return true;
                case BreakableWallObject wall when wall.IsSolid:
                    wall.CreateMovement(_movement);
                    return Consume();
                case BorderObject border:
                    return !border.AllowsProjectiles && Consume();
                case TransportObject transport:
                    return ApplyTransport(transport, other);
                case WindCellObject _:
                    _handledContacts.Add(other);
                    return ApplyMovement(target.CreateMovement(_movement), target.Cell, other);
                case RotateReflector rotor:
                    return ApplyMovement(rotor.ReflectTraveller(_movement, _collider), target.Cell, other);
                case Rotate90Object _:
                    return ApplyMovement(target.CreateMovement(_movement), target.Cell, other);
                default:
                    if (target.IsSolid) return Consume();
                    _handledContacts.Add(other);
                    target.ApplyState(_ball.Model);
                    return false;
            }
        }

        private bool Consume()
        {
            Despawn();
            return true;
        }

        private bool ApplyMovement(BallMovement next, Vector3Int cell, Collider2D contact)
        {
            if (next == _movement) return false;

            _handledContacts.Add(contact);
            _rigidbody.position = _map.MapGrid.CellToWorldCenter(cell);
            _movementBeforeWind = next.IsTemporary ? _movement : null;
            if (next.IsTemporary)
                _windEnd = _map.MapGrid.CellToWorldCenter(cell + (Vector3Int)next.Direction * next.Cells);

            _movement = next;
            return true;
        }

        private bool ApplyTransport(TransportObject entrance, Collider2D contact)
        {
            if (!entrance.TryGetExit(_movement.Direction, out TransportObject exit, out Vector2Int direction))
                return Consume();

            Vector2 destination = _map.MapGrid.CellToWorldCenter(exit.Cell);
            _rigidbody.position = destination;
            if (exit.TryGetComponent(out Collider2D exitCollider))
                _handledContacts.Add(exitCollider);
            entrance.PlayTransportSound();

            if (entrance is PipeObject)
            {
                _movement = BallMovement.Straight(direction);
                _movementBeforeWind = null;
            }
            else if (_movementBeforeWind != null)
            {
                _windEnd += destination - (Vector2)_map.MapGrid.CellToWorldCenter(entrance.Cell);
            }

            return true;
        }

        public void Despawn()
        {
            if (_isConsumed) return;
            _isConsumed = true;
            _collider.enabled = false;
            enabled = false;
            Destroy(gameObject);
        }
    }
}
