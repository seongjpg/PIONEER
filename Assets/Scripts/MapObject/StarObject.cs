// 역할: 별 오브젝트로, 공이 닿으면 순서와 상관없이 획득되고 런이 끝나면 다시 나타난다.
// 의존: GridObject(상속), BallModel, ObjectSound, SpriteRenderer, Collider2D
// 템플릿 스크립트입니다

using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Templet
{
    // 별
    public class StarObject : GridObject
    {
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Collider2D _collider;

        private bool _isCollected;
        private bool _savedCollected;
        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            RefreshVisual();
        }

        // 공이 닿으면 별을 획득한다
        public override void ApplyState(BallModel model)
        {
            TryCollect(model);
        }

        // 아직 획득하지 않은 별이면 획득하고 숨긴다
        internal bool TryCollect(BallModel model)
        {
            if (_isCollected) return false;

            _isCollected = true;
            if (_objectSound != null) _objectSound.PlayInteractionSound();
            RefreshVisual();
            model.CollectStar();
            return true;
        }

        // 런 시작 전 획득 상태를 저장한다
        public override void SaveRunState()
        {
            _savedCollected = _isCollected;
        }

        // 런 종료 후 저장한 상태로 되돌린다
        public override void RestoreRunState()
        {
            _isCollected = _savedCollected;
            RefreshVisual();
        }

        // 획득하면 숨긴다
        private void RefreshVisual()
        {
            if (_collider != null) _collider.enabled = !_isCollected;
            if (_renderer != null) _renderer.enabled = !_isCollected;
        }
    }
}