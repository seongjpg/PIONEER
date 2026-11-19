// 역할: 시범용 별 오브젝트로, 순서가 맞으면 획득되고 다른 별의 획득 신호로 활성 표시를 바꾼다.
// 의존: GridObject(상속), BallModel, SpriteRenderer, Collider2D
// 템플릿 스크립트입니다

using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Templet
{
    // 시범용 별 (브론즈 1, 실버 2, 골드 3)
    public class StarObject : GridObject
    {
        [SerializeField] private int _tier = 1;
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Collider2D _collider;
        [SerializeField] private float _inactiveAlpha = 0.3f;

        private bool _isCollected;
        private bool _isActive;
        private bool _savedCollected;
        private bool _savedActive;
        private ObjectSound objectSound;

        public int Tier => _tier;

        // 브론즈만 처음부터 활성으로 시작한다
        private void Awake()
        {   
            objectSound = GetComponent<ObjectSound>();
            _isActive = _tier == 1;
            RefreshVisual();
        }

        // 순서가 맞으면 별을 획득하고 다른 별에 신호를 보낸다
        public override void ApplyState(BallModel model)
        {
            TryCollect(model);
        }

        internal bool TryCollect(BallModel model)
        {
            if (_isCollected || !model.TryCollectStar(_tier)) return false;

            _isCollected = true;

            objectSound.PlayInteractionSound();
            RefreshVisual();
            SendSignal();
            return true;
        }

        // 바로 앞 등급 별이 획득되면 활성으로 바뀐다
        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is StarObject star && star.Tier == _tier - 1)
            {
                _isActive = true;
                RefreshVisual();
            }
        }

        // 런 시작 전 획득·활성 상태를 저장한다
        public override void SaveRunState()
        {
            _savedCollected = _isCollected;
            _savedActive = _isActive;
        }

        // 런 종료 후 저장한 상태로 되돌린다
        public override void RestoreRunState()
        {
            _isCollected = _savedCollected;
            _isActive = _savedActive;
            RefreshVisual();
        }

        // 획득하면 숨기고, 비활성이면 흐리게 표시한다
        private void RefreshVisual()
        {
            if (_collider != null) _collider.enabled = !_isCollected;
            if (_renderer == null) return;

            _renderer.enabled = !_isCollected;
            Color color = _renderer.color;
            color.a = _isActive ? 1f : _inactiveAlpha;
            _renderer.color = color;
        }
    }
}
