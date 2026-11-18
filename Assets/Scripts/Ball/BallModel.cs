// 역할: 별 획득 개수와 재질을 관리하고 별 획득·사망·클리어를 알린다.
// MVC의 Model인 순수 클래스이며, GridObject가 IBallStateChanger로 상태를 바꾼다.

using System;

namespace Pioneer.Ball
{
    // 공의 별 획득·사망·클리어 상태
    public class BallModel
    {
        // 맵마다 별은 3개다
        public const int StarCount = 3;

        private int _collectedCount;

        public event Action StarCollected;
        public event Action Died;
        public event Action Cleared;

        public int CollectedCount => _collectedCount;

        private BallMaterial _material = BallMaterial.Normal;

        public event Action<BallMaterial> MaterialChanged;

        public BallMaterial Material => _material;

        // 공의 재질을 바꾸고, 실제로 바뀌었을 때만 알린다
        public void SetMaterial(BallMaterial material)
        {
            if (_material == material) return;

            _material = material;
            MaterialChanged?.Invoke(material);
        }

        // 재질을 기본으로 되돌린다 - 런 시작(Launch)·정지(Stop) 시 사용
        public void ResetMaterial()
        {
            SetMaterial(BallMaterial.Normal);
        }

        // 별을 하나 획득하고, 3개째면 클리어를 알린다
        public void CollectStar()
        {
            _collectedCount++;
            StarCollected?.Invoke();
            if (_collectedCount >= StarCount) Cleared?.Invoke();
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