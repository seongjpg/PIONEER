// 역할: 별 획득 순서·개수를 관리하고 별 획득·사망·클리어를 알린다.
// MVC의 Model인 순수 클래스이며, GridObject가 IBallStateChanger로 상태를 바꾼다.

using System;

namespace Pioneer.Ball
{
    // 공의 별 획득·사망·클리어 상태
    public class BallModel
    {
        private int _collectedCount; // 현재 공이 획득한 목표의 수

        public event Action<int> StarCollected;
        public event Action Died;
        public event Action Cleared;

        public int CollectedCount => _collectedCount;

        // 해당 등급(브론즈, 실버, 골드)의 별이 지금 획득 가능한지 반환한다
        public bool IsStarActive(int tier) { return false; }

        // 순서에 맞으면 별을 획득하고, 3개째면 클리어를 알린다
        public bool TryCollectStar(int tier) { return false; }

        // 사망을 알린다
        public void Kill() { }

        // 획득한 별을 모두 초기화한다 - 런 시작(Launch) 시 사용
        public void ResetStars() { }
    }
}
