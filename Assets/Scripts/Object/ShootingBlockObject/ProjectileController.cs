
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using Pioneer.Templet;

namespace Pioneer.Objects
{
    // 역할: 일회용 탄환의 직진 이동, 충돌 처리 및 소멸을 담당한다.
    // 의존: Rigidbody2D, CircleCollider2D, BallController, MapRoot
    // 기존 StarObject와 BreakableWallObject의 효과를 재사용한다.
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class ProjectileController : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float _cellsPerSecond = 7.5f;

        private Rigidbody2D _rigidbody;
        private CircleCollider2D _collider;

        private Vector2Int _direction;
        private BallController _ball;
        private MapRoot _map;
        private GridObject _owner;
        private bool _isConsumed;

        private ContactFilter2D _filter;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>();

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

        // 발사 방향과 필요한 참조를 받아 이동을 준비한다.
        public void Initialize(
            Vector2Int direction,
            BallController ball,
            MapRoot map,
            GridObject owner)
        {
            _direction = direction;
            _ball = ball;
            _map = map;
            _owner = owner;

            Physics2D.IgnoreCollision(
                _collider, owner.GetComponent<Collider2D>());

            Physics2D.IgnoreCollision(
                _collider, ball.GetComponent<Collider2D>());
        }

        // 매 물리 스텝마다 충돌 경로를 검사하고 직진한다.
        private void FixedUpdate()
        {
            if (_isConsumed) return;

            if (_ball == null || !_ball.IsRunning)
            {   
                Despawn();
                return;
            }

            float distance = _cellsPerSecond * Time.fixedDeltaTime;

            _hits.Clear();
            _collider.Cast(_direction, _filter, _hits, distance);

            // 가까운 충돌 대상부터 확인한다.
            foreach (RaycastHit2D hit in _hits)
            {
                Collider2D other = hit.collider;

                // 다른 탄환, 메인 공, 발사 블록은 무시한다.
                if (other.GetComponentInParent<ProjectileController>() != null)
                    continue;

                if (other.GetComponentInParent<BallController>() == _ball)
                    continue;

                GridObject target = other.GetComponentInParent<GridObject>();

                if (target == _owner)
                    continue;

                if (target is StarObject star)
                {
                    star.ApplyState(_ball.Model);
                }
                else if (target is BreakableWallObject wall)
                {
                    wall.CreateMovement(
                        BallMovement.Straight(_direction));
                }

                Despawn();
                return;
            }

            Vector2 current = _rigidbody.position;
            Vector2 next = current + (Vector2)_direction * distance;

            _rigidbody.MovePosition(next);
        }

        // 효과 중복 적용을 방지하고 탄환을 제거한다.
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