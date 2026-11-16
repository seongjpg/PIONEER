// 역할: 시범용 한 칸짜리 바람 블록으로, 이 칸을 지나는 공을 바람 방향으로 한 칸 민다.
// 의존: GridObject(상속), BallMovement
// 선풍기(WindObject) 없이 단독으로 놓는 바람 칸이다. 템플릿 스크립트입니다.
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Templet
{
    public class WindCellObject : GridObject
    {
        [SerializeField] private Vector2Int _direction = Vector2Int.right;

        private ObjectSound _objectSound;

        public Vector2Int Direction => _direction;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        // 바람과 수직으로 들어온 공을 바람 방향으로 한 칸 민 뒤 원래 이동으로 돌려보낸다
        public override BallMovement CreateMovement(BallMovement current)
        {
            if (!CanPush(current)) return current;

            _objectSound?.PlayInteractionSound();
            return BallMovement.TemporaryMove(_direction, 1);
        }

        // 수직 진입이고, 임시 이동 중이 아니며, 밀려날 칸이 맵 안의 빈 칸(또는 통과 오브젝트)일 때만 민다
        private bool CanPush(BallMovement current)
        {
            bool parallel = current.Direction == _direction || current.Direction == _direction * -1;
            if (parallel || current.IsTemporary) return false;

            Vector3Int target = Cell + (Vector3Int)_direction;
            if (!Map.MapGrid.IsInside(target)) return false;

            GridObject obstacle = Map.GetObjectAt(target);
            return obstacle == null || !obstacle.IsSolid;
        }
    }
}
