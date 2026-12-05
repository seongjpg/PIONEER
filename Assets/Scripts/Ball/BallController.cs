// 역할: 공을 현재 이동 방식(BallMovement)대로 움직이고, 오브젝트 접촉 시 정렬 후 상태·이동 변경을 적용하며, 사망 시 연출 후 정지를 요청한다.
// 의존: BallModel, BallView, BallMovement, MapGrid·IBallMovementChanger·IBallStateChanger
// 정렬·사망 연출 대기는 FixedUpdate 스텝 수로 세며, 사망·클리어는 이벤트로 InGameManager에 알린다.
using System;
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.Ball
{
    // 공 이동·접촉·사망 제어
    [RequireComponent(typeof(Rigidbody2D))]
    public class BallController : MonoBehaviour, IDirectionalInteractor
    {
        [SerializeField] private BallView _view;
        [SerializeField] private float _cellsPerSecond = 7.5f;
        [SerializeField] private int _deathEffectSteps = 25;

        private Rigidbody2D _rigidbody;
        private BallModel _model;
        private MapGrid _mapGrid;
        private BallMovement _currentMovement;
        private readonly Stack<BallMovement> _suspendedMovements = new Stack<BallMovement>();
        private Vector3 _spawnPosition;
        private Vector2Int _facing = Vector2Int.down;
        private IBallMovementChanger _pendingMovementChanger;
        private IBallStateChanger _pendingStateChanger;
        private bool _pendingTransport;
        private TransportObject _transportExit;
        // 벽 반사 직후 상호 작용한 반사판. 이탈 전 추가 Enter에 의한 중복 반사를 막는다.
        private GridObject _wallReturnReflector;
        private Vector3 _pendingSnapPosition;
        private Vector3 _temporaryEndPosition;
        private int _alignStepsRemaining;
        private int _deathStepsRemaining;
        private int _temporaryStepsRemaining;
        private bool _isRunning;
        private bool _isDying;
        private bool _isPaused;

        public event Action Cleared;
        public event Action Died;

        internal event Action<Vector2, Vector2Int> StepStarted;
        internal event Action PathReset;
        internal event Action<GridObject, Vector2Int, Vector2Int> TurnedAtContact;
        internal bool IsMotionPaused => _isPaused;

        // 실행 순서와 상관없이 쓸 수 있도록 처음 접근할 때 만든다
        public BallModel Model
        {
            get
            {
                if (_model == null) _model = new BallModel();
                return _model;
            }
        }

        public bool IsRunning => _isRunning;
        public bool IsDying => _isDying;
        // 사망 연출 진행도(0~1)이며, 사망 연출 중이 아니면 0이다
        public float DeathProgress => _isDying && _deathEffectSteps > 0 ? 1f - (float)_deathStepsRemaining / _deathEffectSteps : 0f;
        // 방향 블록에 현재 이동 방향만 제공한다.
        public Vector2Int InteractionDirection => _currentMovement?.Direction ?? Vector2Int.zero;

        // 처음 접근할 때 Rigidbody2D를 캐싱하고 Kinematic·보간으로 설정한다
        private Rigidbody2D Rigid
        {
            get
            {
                if (_rigidbody == null)
                {
                    _rigidbody = GetComponent<Rigidbody2D>();
                    _rigidbody.bodyType = RigidbodyType2D.Kinematic;
                    _rigidbody.useFullKinematicContacts = true;
                    _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
                }
                return _rigidbody;
            }
        }

        // 한 FixedUpdate 스텝에 움직이는 거리 (칸 크기 1 기준)
        private float StepDistance => _cellsPerSecond * Time.fixedDeltaTime;
        private bool HasPendingChange => _pendingMovementChanger != null || _pendingStateChanger != null;

        // 칸 수가 정해진 임시 이동 중인지 판정
        private bool HasTimedTemporary => _currentMovement != null && _currentMovement.IsTemporary && _currentMovement.Cells > 0;

        // Rigidbody2D 캐싱과 Model 생성
        private void Awake()
        {
            _ = Rigid;
            _ = Model;
        }

        // Model 이벤트 구독
        private void OnEnable()
        {
            Model.StarCollected += HandleStarCollected;
            Model.Died += HandleDied;
            Model.Cleared += HandleCleared;
            Model.MaterialChanged += HandleMaterialChanged;
        }

        // Model 이벤트 구독 해제
        private void OnDisable()
        {
            Model.StarCollected -= HandleStarCollected;
            Model.Died -= HandleDied;
            Model.Cleared -= HandleCleared;
            Model.MaterialChanged -= HandleMaterialChanged;
        }

        // 현재 이동으로 한 스텝 움직이고, 정렬·사망 연출 대기 스텝을 센다
        private void FixedUpdate()
        {
            if (!_isRunning || _isPaused) return;

            if (_isDying)
            {
                _deathStepsRemaining--;
                if (_deathStepsRemaining <= 0) FinishDeath();
                return;
            }

            // 정렬이 끝난 스텝에는 스냅·적용 후 바뀐 이동으로 이어서 움직여 멈칫거림을 없앤다
            // 바람 도착 칸의 반사판은 정렬 스텝 계산에 오차가 있어도 바람 이동이 끝나는 스텝에 적용한다.
            // 원래 방향을 먼저 복원하면 실제로 밀려온 방향이 아닌 방향으로 반사될 수 있다.
            if (HasPendingChange && (_alignStepsRemaining <= 0 || IsTemporaryEndReflection()))
            {
                ApplyPendingChange();
                if (!_isRunning || _isDying) return;
            }

            // 칸 수가 정해진 임시 이동이 끝나면 칸 중앙에 맞추고 보관해 둔 이동으로 돌아간다
            if (HasTimedTemporary && _temporaryStepsRemaining <= 0)
            {
                Teleport(_temporaryEndPosition);
                _temporaryStepsRemaining = 0;
                PopTemporaryMovement();
            }

            if (_currentMovement == null) return;

            StepStarted?.Invoke(Rigid.position, _currentMovement.Direction);
            Vector2 delta = (Vector2)_currentMovement.Direction * StepDistance;
            Rigid.MovePosition(Rigid.position + delta);
            if (HasPendingChange) _alignStepsRemaining--;
            if (HasTimedTemporary) _temporaryStepsRemaining--;
        }

        // 닿은 오브젝트의 두 인터페이스와 스냅 위치를 보관하고 정렬 대기 스텝을 정한다
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_isRunning || _isDying || _currentMovement == null) return;
            TransportObject transport = other.GetComponent<TransportObject>();
            if (transport != null && transport == _transportExit) return;
            if (!other.TryGetComponent(out IBallMovementChanger movementChanger)) return;
            // 복귀 칸에서 이미 반사했으므로 스냅 이후 발생한 진입 이벤트는 다시 적용하지 않는다.
            if (_wallReturnReflector != null && ReferenceEquals(movementChanger, _wallReturnReflector)) return;
            other.TryGetComponent(out IBallStateChanger stateChanger);

            // 쇠 공이 파괴 가능한 벽에 닿으면 그 자리에서 바로 부수고 그대로 지나간다 (정렬·스냅 없음).
            // 정렬을 거치면 벽을 막는 오브젝트로 보고 앞 칸 중앙으로 되돌아가 멈칫거리므로 따로 처리한다.
            if (movementChanger is BreakableWallObject wall && wall.IsSolid && Model.Material == BallMaterial.Iron)
            {
                wall.ApplyState(Model);
                return;
            }

            if (HasPendingChange)
            {
                Debug.LogWarning($"[BallController] 정렬 중에 새 오브젝트({other.name})에 닿아 이전 대기를 덮음.");
            }

            _pendingMovementChanger = movementChanger;
            _pendingStateChanger = stateChanger;
            _pendingTransport = transport != null &&
                transport.TryGetExit(_currentMovement.Direction, out _, out _);
            bool isSolid = transport != null ? !_pendingTransport : movementChanger.IsSolid;
            _pendingSnapPosition = GetSnapPosition(other.transform.position, isSolid);
            _alignStepsRemaining = CalculateAlignSteps(_pendingSnapPosition);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            // 반사판을 벗어난 뒤 다시 접근할 때는 정상적으로 상호작용할 수 있게 한다.
            if (_wallReturnReflector != null && other.gameObject == _wallReturnReflector.gameObject)
                _wallReturnReflector = null;
            if (_transportExit != null && other.gameObject == _transportExit.gameObject)
                _transportExit = null;
        }

        // 맵 좌표계와 스폰 칸을 정하고 공을 그 자리에 둔다
        public void SetSpawn(MapGrid mapGrid, Vector3Int spawnCell)
        {
            // 새 스폰에 이전 맵의 반사판 중복 방지 기록을 넘기지 않는다.
            _wallReturnReflector = null;
            _transportExit = null;
            _mapGrid = mapGrid;
            _spawnPosition = mapGrid.CellToWorldCenter(spawnCell);
            Teleport(_spawnPosition);
            PathReset?.Invoke();
        }

        // 편집 중 표시할 출발 방향을 정하고 화살표를 갱신한다
        public void SetFacing(Vector2Int direction)
        {
            _facing = direction;
            if (!_isRunning && _view != null) _view.ShowDirection(_facing);
        }

        // 별을 초기화하고 출발 방향으로 공을 출발시킨다 (런 중에는 화살표를 숨긴다)
        public void Launch(Vector2Int direction)
        {
            if (_isRunning) return;

            Model.ResetStars();
            Model.ResetMaterial();
            ClearMotionState();
            _currentMovement = BallMovement.Straight(direction);
            _isRunning = true;
            if (_view != null) _view.HideDirection();
        }

        // 공을 멈추고 이동 기록을 비운 뒤 스폰 위치로 되돌리고 화살표를 다시 보인다
        public void Stop()
        {
            _isRunning = false;
            _isDying = false;
            ClearMotionState();
            Model.ResetMaterial();
            Teleport(_spawnPosition);
            PathReset?.Invoke();
            if (_view != null)
            {
                _view.SetVisible(true);
                _view.ShowDirection(_facing);
            }
        }

        // 접촉이 겹쳐도 사망 연출은 한 번만 시작한다.
        public void Kill()
        {
            TryKill();
        }

        internal bool TryKill()
        {
            if (!_isRunning || _isDying || _isPaused) return false;

            _model.Kill();
            return true;
        }

        // 일시정지 여부를 바꾼다
        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

        // 새 이동의 영구·일시 여부에 따라 교체 또는 일시 진입을 고른다
        private void ApplyMovement(BallMovement next)
        {
            if (next == null || next == _currentMovement) return;

            if (next.IsTemporary) PushTemporaryMovement(next);
            else ReplaceMovement(next);
        }

        // 현재 이동을 영구 교체한다
        private void ReplaceMovement(BallMovement next)
        {
            _currentMovement = next;
        }

        // 현재 이동을 보관하고 일시 이동에 들어간다
        private void PushTemporaryMovement(BallMovement next)
        {
            _suspendedMovements.Push(_currentMovement);
            _currentMovement = next;
            if (next.Cells <= 0) return;

            // 칸 중앙에 스냅된 직후이므로 끝 위치와 남은 스텝을 칸 수로 정한다
            _temporaryEndPosition = Rigid.position + (Vector2)next.Direction * next.Cells;
            _temporaryStepsRemaining = Mathf.FloorToInt(next.Cells / StepDistance);
        }

        // 일시 이동을 끝내고 보관해 둔 이동으로 돌아간다
        private void PopTemporaryMovement()
        {
            if (_suspendedMovements.Count > 0) _currentMovement = _suspendedMovements.Pop();
        }

        // 속도와 칸 중앙까지 남은 거리로 정렬 대기 스텝 수를 계산한다
        private int CalculateAlignSteps(Vector3 snapPosition)
        {
            Vector2 toSnap = (Vector2)snapPosition - Rigid.position;
            float distance = Vector2.Dot(toSnap, _currentMovement.Direction);
            return distance <= 0f ? 0 : Mathf.FloorToInt(distance / StepDistance);
        }

        // 임시 이동의 도착 칸에 예약된 일반·회전 반사판만 처리 시점을 맞춘다.
        // 벽·포탈·파이프 등 다른 오브젝트와 도착 칸 밖의 예약은 기존 정렬 순서를 유지한다.
        private bool IsTemporaryEndReflection()
        {
            if (!HasTimedTemporary || _temporaryStepsRemaining > 0) return false;
            if (!(_pendingMovementChanger is Rotate90Object) && !(_pendingMovementChanger is RotateReflector))
                return false;

            return _mapGrid.WorldToCell(_pendingSnapPosition) == _mapGrid.WorldToCell(_temporaryEndPosition);
        }

        // 막는 오브젝트면 앞 칸 중앙, 아니면 오브젝트 칸 중앙을 스냅 위치로 반환한다
        private Vector3 GetSnapPosition(Vector3 targetPosition, bool isSolid)
        {
            Vector3Int targetCell = _mapGrid.WorldToCell(targetPosition);
            if (!isSolid) return _mapGrid.CellToWorldCenter(targetCell);

            Vector3Int back = (Vector3Int)_currentMovement.Direction;
            return _mapGrid.CellToWorldCenter(targetCell - back);
        }

        // 정렬이 끝나면 스냅 후 상태 변경, 이동 변경 순서로 적용한다
        private void ApplyPendingChange()
        {
            IBallMovementChanger movementChanger = _pendingMovementChanger;
            IBallStateChanger stateChanger = _pendingStateChanger;
            bool shouldTransport = _pendingTransport;
            ClearPending();
            if (movementChanger is TransportObject transport)
            {
                if (transport != null) ApplyTransport(transport, shouldTransport);
                return;
            }
            Teleport(_pendingSnapPosition);

            // 파괴 가능한 벽은 ApplyState에서 부서져 IsSolid가 바뀔 수 있으므로, 변경 전 값과 진입 방향을 보관한다.
            bool wasSolid = movementChanger != null && movementChanger.IsSolid;
            Vector2Int incoming = _currentMovement.Direction;
            if (stateChanger != null) stateChanger.ApplyState(Model);

            // 상태 변경으로 사망·클리어가 났으면 이동은 바꾸지 않는다
            if (!_isRunning || _isDying) return;

            if (movementChanger != null) ApplyContactMovement(movementChanger);
            // 실제로 반대 방향으로 튕긴 경우만 재처리한다. 쇠 공이 파괴 가능한 벽을 부수고 직진하는 경우는 제외한다.
            if (wasSolid && _currentMovement.Direction == -incoming && movementChanger is GridObject obstacle)
                ApplyWallReturnReflection(obstacle);
        }

        // 벽 앞 칸으로 돌아오면 Enter가 다시 발생하지 않아도 그 칸의 반사판만 한 번 적용한다.
        private void ApplyWallReturnReflection(GridObject obstacle)
        {
            MapRoot map = obstacle.GetComponentInParent<MapRoot>();
            if (map == null) return;

            // 공은 이미 벽 앞 칸 중앙으로 스냅된 상태다. 해당 칸의 오브젝트를 조회한다.
            GridObject reflector = map.GetObjectAt(_mapGrid.WorldToCell(Rigid.position));
            // 일반·회전 반사판만 대상으로 하며 다른 오브젝트의 효과는 재실행하지 않는다.
            if (!(reflector is Rotate90Object) && !(reflector is RotateReflector)) return;

            // 스냅으로 새 Enter가 발생하는 경우에도 같은 복귀를 중복 처리하지 않는다.
            _wallReturnReflector = reflector;
            // 벽에서 튕긴 방향을 입력으로 사용하며, 회전·효과음도 기존 반사판 로직을 따른다.
            ApplyContactMovement(reflector);
        }

        private void ApplyContactMovement(IBallMovementChanger source)
        {
            Vector2Int incoming = _currentMovement.Direction;
            bool reflectsTemporary = _currentMovement.IsTemporary &&
                (source is Rotate90Object || source is RotateReflector);
            BallMovement next = source is RotateReflector rotor
                ? rotor.ReflectTraveller(_currentMovement, GetComponent<CircleCollider2D>())
                : source.CreateMovement(_currentMovement);
            ApplyMovement(next);
            // 반사판의 영구 이동이 바람 이동을 대체했으므로 이전 방향 복귀 기록도 끝낸다.
            if (reflectsTemporary && !_currentMovement.IsTemporary)
            {
                _suspendedMovements.Clear();
                _temporaryStepsRemaining = 0;
            }
            Vector2Int outgoing = _currentMovement.Direction;
            if (incoming != outgoing && source is GridObject surface)
                TurnedAtContact?.Invoke(surface, incoming, outgoing);
        }

        private void ApplyTransport(TransportObject entrance, bool shouldTransport)
        {
            Vector2Int incoming = _currentMovement.Direction;
            if (entrance is PipeObject pipe && !pipe.AllowsEntry(incoming))
            {
                TryKill();
                return;
            }

            if (!shouldTransport || !entrance.TryGetExit(incoming, out TransportObject exit, out Vector2Int direction))
            {
                Teleport(GetSnapPosition(entrance.transform.position, true));
                ReplaceWithTransportDirection(-incoming);
                return;
            }

            Vector3 destination = _mapGrid.CellToWorldCenter(exit.Cell);
            _transportExit = exit;
            Teleport(destination);
            PathReset?.Invoke();
            entrance.PlayTransportSound();
            if (entrance is PipeObject)
                ReplaceWithTransportDirection(direction);
            else if (HasTimedTemporary)
                _temporaryEndPosition += destination - _pendingSnapPosition;
        }

        private void ReplaceWithTransportDirection(Vector2Int direction)
        {
            _suspendedMovements.Clear();
            _temporaryStepsRemaining = 0;
            ApplyMovement(BallMovement.Straight(direction));
        }

        // Model의 별 획득을 View 연출로 전달한다
        private void HandleStarCollected()
        {
            if (_view != null) _view.PlayStarCollected();
        }

        // Model의 재질 변경을 View 외관으로 전달한다
        private void HandleMaterialChanged(BallMaterial material)
        {
            if (_view != null) _view.ShowMaterial(material);
        }

        // Model의 사망을 받아 이동을 멈추고 사망 연출을 시작한다
        private void HandleDied()
        {
            if (!_isRunning || _isDying) return;

            _isDying = true;
            _deathStepsRemaining = _deathEffectSteps;
            ClearPending();
            if (_view != null) _view.PlayDeath();
        }

        // 사망 연출 스텝이 끝나면 Died를 알려 InGameManager가 정지하게 한다
        private void FinishDeath()
        {
            _isRunning = false;
            _isDying = false;
            Died?.Invoke();
        }

        // Model의 클리어를 받아 공을 멈추고 알린다
        private void HandleCleared()
        {
            if (!_isRunning || _isDying) return;

            _isRunning = false;
            ClearPending();
            Cleared?.Invoke();
        }

        // 대기 중인 정렬 정보를 비운다
        private void ClearPending()
        {
            _pendingTransport = false;
            _pendingMovementChanger = null;
            _pendingStateChanger = null;
            _alignStepsRemaining = 0;
        }

        // 이동·일시 이동·정렬 대기를 모두 비운다
        private void ClearMotionState()
        {
            ClearPending();
            // 실행 시작·정지 후에도 이전 반사판이 무시되지 않도록 함께 초기화한다.
            _wallReturnReflector = null;
            _transportExit = null;
            _suspendedMovements.Clear();
            _currentMovement = null;
            _temporaryStepsRemaining = 0;
        }

        // 물리 보간 없이 공을 즉시 옮긴다
        private void Teleport(Vector3 position)
        {
            Rigid.position = position;
            transform.position = position;
        }
    }
}
