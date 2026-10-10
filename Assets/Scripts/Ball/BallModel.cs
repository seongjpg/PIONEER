// 역할: 별 획득 순서·개수를 관리하고 별 획득·사망·클리어를 알린다.
// MVC의 Model인 순수 클래스이며, GridObject가 IBallStateChanger로 상태를 바꾼다.

using System;

namespace Pioneer.Ball
{
    // 공의 별 획득·사망·클리어 상태
    public class BallModel
    {
        // 맵마다 별은 브론즈·실버·골드 3개다
        private const int StarCount = 3;

        private int _collectedCount;

        public event Action<int> StarCollected;
        public event Action Died;
        public event Action Cleared;

        public int CollectedCount => _collectedCount;

        // 해당 등급(브론즈 1, 실버 2, 골드 3)의 별이 지금 획득 가능한지 반환한다
        public bool IsStarActive(int tier)
        {
            return tier == _collectedCount + 1;
        }

        // 순서에 맞으면 별을 획득하고, 3개째면 클리어를 알린다
        public bool TryCollectStar(int tier)
        {
            if (!IsStarActive(tier)) return false;

            _collectedCount++;
            StarCollected?.Invoke(tier);
            if (_collectedCount >= StarCount) Cleared?.Invoke();
            return true;
        }

        // 사망을 알린다
        public void Kill()
        {
            Died?.Invoke();
        }

        // 획득한 별을 모두 초기화한다 - 런 시작(Launch) 시 사용
        public void ResetStars()
        {
            _collectedCount = 0;
        }
    }
}
