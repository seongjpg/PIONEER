// 역할: 파괴 가능 벽 오브젝트, 공에 특정 횟수 접촉하면 맵에서 사라짐
// 의존: GridObject(상속)
// 템플릿 스크립트 입니다.

using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Objects
{
    public class BreakableWallObject : GridObject
    {
        [SerializeField, Min(1)]
        private int _maxHits = 3;

        // 3D 모델 전체를 관리
        [SerializeField]
        private GameObject _visualRoot;

        [SerializeField]
        private Collider2D _collider;

        private int _hitCount;
        private bool _isBroken;
        private ObjectSound objectSound;

        // 런 시작 전 상태 저장
        private int _savedHitCount;
        private bool _savedIsBroken;

        public override bool IsSolid => !_isBroken;
        public int RemainingHits => _isBroken ? 0 : Mathf.Max(0, _maxHits - _hitCount);

        private void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
            RefreshVisual();
        }

        // 공이 충돌하면 횟수를 증가시키고 반사
        public override BallMovement CreateMovement(
            BallMovement current)
        {  
            objectSound.PlayInteractionSound();

            if (_isBroken)
                return current;

            _hitCount++;

            Debug.Log($"벽 충돌: {_hitCount}/{_maxHits}");

            if (_hitCount >= _maxHits)
            {
                _isBroken = true;
                RefreshVisual();

                Debug.Log("벽 파괴!");
            }

            // 기존 벽처럼 반대 방향으로 반사
            return BallMovement.Straight(
                current.Direction * -1
            );
        }

        // 쇠 공이면 횟수와 상관없이 바로 부서진다
        // BallController가 CreateMovement보다 먼저 호출하므로, 이어지는 CreateMovement는 반사 없이 현재 이동을 돌려준다
        public override void ApplyState(BallModel model)
        {   
            if (_isBroken || model.Material != BallMaterial.Iron) return;

            objectSound.PlayInteractionSound();

            _isBroken = true;
            RefreshVisual();
        }

        // 런 시작 전 상태 저장
        public override void SaveRunState()
        {
            _savedHitCount = _hitCount;
            _savedIsBroken = _isBroken;
        }

        // 런 종료 후 저장된 상태로 복원
        public override void RestoreRunState()
        {
            _hitCount = _savedHitCount;
            _isBroken = _savedIsBroken;

            RefreshVisual();

            // Debug.Log("벽 복구 완료!");
        }

        // 파괴 여부에 따라 외형 및 충돌 활성화
        private void RefreshVisual()
        {
            if (_visualRoot != null)
                _visualRoot.SetActive(!_isBroken);

            if (_collider != null)
                _collider.enabled = !_isBroken;
        }
    }
}
