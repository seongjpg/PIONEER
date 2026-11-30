// 역할: 원본 공의 이동량을 반대로 따라가고, 접촉한 오브젝트의 상태 변경과 사망·클리어를 처리한다.
// 의존: BallController, BallModel, BallView, MapGrid, IBallStateChanger, IDirectionalInteractor
// 원본의 직전 물리 스텝 위치를 읽으므로 한 스텝 늦게 추종하며, 별 획득 개수와 클리어는 원본에 합산한다.
using System;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.ReverseBall
{
    // 반대 방향 추종·접촉·사망 제어
    // 원본이 다음 이동을 예약하기 전에 직전 물리 스텝의 위치를 읽는다.
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class ReverseBallController : MonoBehaviour, IDirectionalInteractor
    {
        [SerializeField] private BallController _source;
        [SerializeField] private BallView _view;

        private Rigidbody2D _rigidbody;
        private Rigidbody2D _sourceRigidbody;
        private BallController _boundSource;
        private BallModel _model;
        private Vector3 _spawnPosition;
        private Vector2 _previousSourcePosition;
        private Vector2Int _interactionDirection;
        private bool _wasRunning;
        private bool _isFailed;
        private bool _isSourceEnded;
        private bool _isCleared;
        private bool _hasSpawn;

        public event Action Failed;
        public event Action Cleared;

        public BallModel Model => _model;
        public bool HasFailed => _isFailed;
        public BallController Source => _source;
        // 방향 블록에 현재 추종 이동 방향만 제공한다.
        public Vector2Int InteractionDirection => CanInteract ? _interactionDirection : Vector2Int.zero;

        // 원본과 추종체가 실행 중일 때만 접촉 효과를 받는다.
        private bool CanInteract => _hasSpawn && isActiveAndEnabled && _source != null && _source.isActiveAndEnabled
            && _source.IsRunning && !_source.IsDying && _wasRunning && !_isFailed && !_isSourceEnded && !_isCleared;

        // Rigidbody2D 캐싱과 Model 생성
        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.gravityScale = 0;
            _rigidbody.useFullKinematicContacts = true;
            _model = new BallModel();
        }

        // 원본의 Awake가 끝난 뒤 이벤트 구독을 다시 시도
        private void Start()
        {
            SubscribeSource();
        }

        // Model과 원본 이벤트 구독
        private void OnEnable()
        {
            _model.StarCollected += HandleStarCollected;
            _model.Died += Kill;
            if (_rigidbody != null) SubscribeSource();
        }

        // Model과 원본 이벤트 구독 해제
        private void OnDisable()
        {
            _model.StarCollected -= HandleStarCollected;
            _model.Died -= Kill;
            UnsubscribeSource();
        }

        // 맵 좌표계의 스폰 칸을 정하고 공을 그 자리에 둔다
        public void SetSpawn(MapGrid mapGrid, Vector3Int spawnCell)
        {
            _spawnPosition = mapGrid.CellToWorldCenter(spawnCell);
            Teleport(_spawnPosition);
            _hasSpawn = true;
        }

        // 추종할 원본을 교체하고 현재 위치부터 이동량을 관찰한다
        public void SetSource(BallController source)
        {
            UnsubscribeSource();
            _source = source;
            if (isActiveAndEnabled) SubscribeSource();
        }

        // 원본 물리 컴포넌트를 캐싱하고 사망·클리어 이벤트를 구독한다
        private void SubscribeSource()
        {
            if (_source == null || _source.Model == null || _boundSource == _source) return;
            _boundSource = _source;
            _model.SetStarSource(_source.Model);
            _sourceRigidbody = _source.GetComponent<Rigidbody2D>();
            _previousSourcePosition = _sourceRigidbody.position;
            _source.Model.Died += HandleSourceDied;
            _source.Cleared += HandleSourceCleared;
        }

        // 실제 구독했던 원본의 이벤트를 해제하고 참조를 비운다
        private void UnsubscribeSource()
        {
            if (_boundSource != null)
            {
                if (_boundSource.Model != null) _boundSource.Model.Died -= HandleSourceDied;
                _boundSource.Cleared -= HandleSourceCleared;
            }
            _boundSource = null;
            _sourceRigidbody = null;
        }

        // 원본의 실행 상태를 확인하고 직전 물리 스텝의 이동량만큼 반대로 움직인다
        private void FixedUpdate()
        {
            if (!_hasSpawn || _source == null || !_source.isActiveAndEnabled) return;
            SubscribeSource();
            if (_sourceRigidbody == null) return;
            Vector2 current = _sourceRigidbody.position;
            if (!_source.IsRunning)
            {
                // Stop은 방향을 비우지만 클리어는 유지하므로, 클리어 위치는 그대로 둔다.
                if (_source.InteractionDirection == Vector2Int.zero) ResetFollower();
                _wasRunning = false;
                _previousSourcePosition = current;
                return;
            }
            if (!_wasRunning)
            {
                ResetFollower();
                _wasRunning = true;
                _previousSourcePosition = current;
            }
            Vector2 delta = _previousSourcePosition - current;
            _previousSourcePosition = current;
            if (_isFailed || _isSourceEnded || _isCleared) return;
            _interactionDirection = GetMovementDirection(delta);

            _rigidbody.MovePosition(_rigidbody.position + delta);
        }

        // 한 축으로 움직였을 때 방향 블록에 전달할 상하좌우 방향을 구한다
        private Vector2Int GetMovementDirection(Vector2 delta)
        {
            if (delta.y == 0f)
            {
                if (delta.x > 0f) return Vector2Int.right;
                if (delta.x < 0f) return Vector2Int.left;
            }
            else if (delta.x == 0f)
            {
                if (delta.y > 0f) return Vector2Int.up;
                if (delta.y < 0f) return Vector2Int.down;
            }

            // 정지 또는 두 축이 함께 변한 위치 보정은 한 방향으로 임의 해석하지 않는다.
            return Vector2Int.zero;
        }

        // 추종체를 스폰 위치로 되돌리고 재질·사망·클리어 상태를 초기화한다
        public void ResetFollower()
        {
            Teleport(_spawnPosition);
            _rigidbody.velocity = Vector2.zero;
            _isFailed = false;
            _isSourceEnded = false;
            _isCleared = false;
            _interactionDirection = Vector2Int.zero;
            // 공유 별 개수는 원본 Launch에서 한 번만 초기화한다.
            _model.ResetMaterial();
            if (_view != null) _view.SetVisible(true);
        }

        // 닿은 오브젝트의 상태 변경을 자신의 Model에 적용한다
        // 이동은 원본 추종으로만 결정하므로 오브젝트의 이동 변경은 적용하지 않는다.
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!CanInteract) return;
            if (!other.TryGetComponent(out IBallStateChanger stateChanger)) return;

            stateChanger.ApplyState(_model);
        }

        // Model의 별 획득을 View 연출로 전달한다
        private void HandleStarCollected()
        {
            if (_view != null) _view.PlayStarCollected();
        }

        // 추종체 사망 연출을 시작하고 원본의 사망 처리로 게임 실패를 전달한다
        public void Kill()
        {
            if (_isFailed || _isSourceEnded || _isCleared || _source == null || !_source.IsRunning) return;
            // 원본의 중복 사망·일시정지 검사와 사망 연출 흐름을 함께 사용한다.
            if (!_source.TryKill()) return;
            _isFailed = true;
            _rigidbody.velocity = Vector2.zero;
            if (_view != null) _view.PlayDeath();
            Failed?.Invoke();
        }

        // 원본이 사망하면 추종 이동을 멈춘다
        private void HandleSourceDied()
        {
            _isSourceEnded = true;
            _rigidbody.velocity = Vector2.zero;
        }

        // 원본이 클리어하면 추종 이동을 멈추고 현재 위치를 유지한다
        private void HandleSourceCleared()
        {
            if (_isCleared) return;
            _isCleared = true;
            _isSourceEnded = true;
            _rigidbody.velocity = Vector2.zero;
            Cleared?.Invoke();
        }

        // 물리 보간 없이 공을 즉시 옮긴다
        private void Teleport(Vector3 position)
        {
            // 비활성 상태로 배치된 추종체도 맵 로드 시 스폰을 지정할 수 있다.
            if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.position = position;
            transform.position = position;
        }
    }
}
