using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    // 역할: 메인 공을 반사시키고 설정된 방향으로 탄환을 발사한다.
    // 의존: GridObject, BallMovement, BallController, ProjectileController
    [RequireComponent(typeof(BoxCollider2D))]
    public class ShootingBlockObject : GridObject
    {
        private enum FiringDirection
        {
            [InspectorName("진입 방향")] Incoming = 0,
            [InspectorName("위")] Up = 1,
            [InspectorName("아래")] Down = 2,
            [InspectorName("왼쪽")] Left = 3,
            [InspectorName("오른쪽")] Right = 4
        }

        [SerializeField] private ProjectileController _projectilePrefab;
        [SerializeField] private FiringDirection _firingDirection;

        private BoxCollider2D _collider;
        private BallController _ball;

        internal bool HasFixedFiringDirection => _firingDirection != FiringDirection.Incoming;
        public override bool IsSolid => true;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            _collider = GetComponent<BoxCollider2D>();
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            Vector2Int reboundDirection = -current.Direction;
            Vector2Int firingDirection = GetFiringDirection(current.Direction);

            // 발사구로 들어오는 공은 반사 후 발사 방향과 같은 쪽으로 되돌아간다.
            if (_firingDirection == FiringDirection.Incoming || firingDirection != reboundDirection)
            {
                if (_ball == null)
                    _ball = FindFirstObjectByType<BallController>();

                SpawnProjectile(firingDirection, _ball);
            }

            return BallMovement.Straight(reboundDirection);
        }

        internal void Fire(Vector2Int incomingDirection, BallController ball)
        {
            SpawnProjectile(GetFiringDirection(incomingDirection), ball);
        }

        private Vector2Int GetFiringDirection(Vector2Int incomingDirection)
        {
            return _firingDirection switch
            {
                FiringDirection.Up => Vector2Int.up,
                FiringDirection.Down => Vector2Int.down,
                FiringDirection.Left => Vector2Int.left,
                FiringDirection.Right => Vector2Int.right,
                _ => incomingDirection
            };
        }

        private void SpawnProjectile(Vector2Int direction, BallController ball)
        {
            if (_projectilePrefab == null || ball == null) return;

            Bounds bounds = _collider.bounds;

            float extent = direction.x != 0
                ? bounds.extents.x
                : bounds.extents.y;

            float radius = _projectilePrefab
                .GetComponent<CircleCollider2D>().radius;

            Vector3 offset = new Vector3(
                direction.x, direction.y, 0f)
                * (extent + radius + 0.05f);

            ProjectileController projectile = Instantiate(
                _projectilePrefab,
                bounds.center + offset,
                Quaternion.identity,
                transform
            );

            projectile.Initialize(direction, ball, Map);
            _objectSound?.PlayInteractionSound();
        }

        // 런 종료 시 이 블록에서 발사한 탄환을 모두 정리한다.
        public override void RestoreRunState()
        {
            foreach (ProjectileController projectile
                     in GetComponentsInChildren<ProjectileController>())
            {
                projectile.Despawn();
            }
        }
    }
}
