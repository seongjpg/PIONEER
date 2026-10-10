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

        public Vector2Int Direction => _direction;
        public bool IsTemporary => _isTemporary;

        // 방향과 일시 여부로 이동 방식을 만든다
        public BallMovement(Vector2Int direction, bool isTemporary)
        {
            _direction = direction;
            _isTemporary = isTemporary;
        }

        // 영구 직진 이동을 만든다
        public static BallMovement Straight(Vector2Int direction) { return new BallMovement(direction, false); }
    }
}
