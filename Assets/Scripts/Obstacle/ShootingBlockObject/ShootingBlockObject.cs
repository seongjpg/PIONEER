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

        public override bool IsSolid => true;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            _collider = GetComponent<BoxCollider2D>();
        }

        // 탄환의 발사 방향과 공의 반사 방향은 독립적으로 결정한다.
        public override BallMovement CreateMovement(BallMovement current)
        {
            if (_ball == null)
                _ball = FindFirstObjectByType<BallController>();

            if (_projectilePrefab != null && _ball != null)
            {
                Vector2Int direction = _firingDirection switch
                {
                    FiringDirection.Up => Vector2Int.up,
                    FiringDirection.Down => Vector2Int.down,
                    FiringDirection.Left => Vector2Int.left,
                    FiringDirection.Right => Vector2Int.right,
                    _ => current.Direction
                };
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

                projectile.Initialize(direction, _ball, Map, this);
                _objectSound?.PlayInteractionSound();
            }

            return BallMovement.Straight(current.Direction * -1);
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
