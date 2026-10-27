// 역할: 공의 이동 방향과 영구·일시 여부를 담는 이동 방식이다.
// GridObject가 생성해 BallController에 넘기는 순수 클래스.
using UnityEngine;

namespace Pioneer.Ball
{
    // 공 이동 방식
    public class BallMovement
    {
        private readonly Vector2Int _direction;
        private readonly bool _isTemporary;
        private readonly int _cells;

        public Vector2Int Direction => _direction;
        public bool IsTemporary => _isTemporary;
        public int Cells => _cells;

        // 방향, 일시 여부, 지속 칸 수(0이면 무기한)로 이동 방식을 만든다
        public BallMovement(Vector2Int direction, bool isTemporary, int cells = 0)
        {
            _direction = direction;
            _isTemporary = isTemporary;
            _cells = cells;
        }

        // 영구 직진 이동을 만든다
        public static BallMovement Straight(Vector2Int direction) { return new BallMovement(direction, false); }

        // 정해진 칸 수만큼 밀리는 임시 이동을 만든다
        public static BallMovement TemporaryMove(Vector2Int direction, int cells) { return new BallMovement(direction, true, cells); }
    }
}
