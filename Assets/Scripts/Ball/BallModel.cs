// 역할: 별 획득 개수와 재질을 관리하고 별 획득·사망·클리어를 알린다.
// MVC의 Model인 순수 클래스이며, GridObject가 IBallStateChanger로 상태를 바꾼다.

using System;

namespace Pioneer.Ball
{
    // 공의 별 획득·사망·클리어 상태
    public class BallModel
    {
        public const int DefaultRequiredStarCount = 3;

        private int _collectedCount;
        private int _requiredStarCount = DefaultRequiredStarCount;
        private bool _cleared;
        private BallModel _starSource;

        public event Action StarCollected;
        public event Action Died;
        public event Action Cleared;

        public int CollectedCount => _starSource != null ? _starSource.CollectedCount : _collectedCount;
        public int RequiredStarCount => _starSource != null ? _starSource.RequiredStarCount : _requiredStarCount;

        // 새 맵의 목표를 적용하고 이전 맵의 획득 진행을 비운다.
        public void ConfigureStarGoal(int requiredStarCount)
        {
            if (requiredStarCount < 1) throw new ArgumentOutOfRangeException(nameof(requiredStarCount));
            if (_starSource != null)
            {
                _starSource.ConfigureStarGoal(requiredStarCount);
                return;
            }
            _requiredStarCount = requiredStarCount;
            ResetStars();
        }

        // 추종체의 별 진행만 원본에 연결한다. 재질과 사망 상태는 각 공이 관리한다.
        internal void SetStarSource(BallModel source)
        {
            _starSource = source;
        }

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

        // 맵의 목표에 도달한 런에서 한 번만 클리어를 알린다.
        public void CollectStar()
        {
            if (CollectedCount >= RequiredStarCount) return;

            if (_starSource != null)
            {
                _starSource.CollectStar();
                StarCollected?.Invoke();
                return;
            }

            _collectedCount++;
            bool reachedGoal = !_cleared && _collectedCount >= _requiredStarCount;
            if (reachedGoal) _cleared = true;
            StarCollected?.Invoke();
            if (reachedGoal) Cleared?.Invoke();
        }

        // 사망을 알린다
        public void Kill()
        {
            Died?.Invoke();
        }

        // 획득한 별을 모두 초기화한다 - 런 시작(Launch) 시 사용
        public void ResetStars()
        {
            if (_starSource != null)
            {
                _starSource.ResetStars();
                return;
            }
            _collectedCount = 0;
            _cleared = false;
        }
    }
}
