// 역할: 편집·실행·클리어 상태를 전환하고 런·정지·클리어·맵 이동 흐름을 총괄한다.
// 의존: InGameState·EditState·RunState·ClearState, MapLoader, PlacementController, BallController(Ball), GameManager
// 비고: 정지·사망은 모두 Stop으로 처리하고, 클리어는 Cleared 이벤트로 알린다. 맵 씬 로드 중에는 상태가 없고, 로드가 끝나면 편집 상태로 들어간다.
using System;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // InGame 흐름 총괄과 상태 머신
    public class InGameManager : MonoBehaviour
    {
        [SerializeField] private MapLoader _mapLoader;
        [SerializeField] private PlacementController _placementController;
        [SerializeField] private BallController _ball;
        [SerializeField] private int _editorWorld;
        [SerializeField] private int _editorMap;

        private InGameState _currentState;
        private EditState _editState;
        private RunState _runState;
        private ClearState _clearState;

        public event Action<InGameState> StateChanged;
        public event Action Cleared;

        public InGameState CurrentState => _currentState;
        public Vector2Int StartDirection { get; private set; } = Vector2Int.down;
        public bool IsPaused { get; private set; }
        public MapLoader MapLoader => _mapLoader;
        public PlacementController PlacementController => _placementController;
        public BallController Ball => _ball;

        // 상태 객체 생성과 참조 캐싱
        private void Awake()
        {
            _editState = new EditState(this);
            _runState = new RunState(this);
            _clearState = new ClearState(this);
        }

        // 공 클리어·사망, 맵 로드 이벤트 구독
        private void OnEnable()
        {
            _ball.Cleared += HandleBallCleared;
            _ball.Died += HandleBallDied;
            _mapLoader.MapLoaded += HandleMapLoaded;
        }

        // 공 클리어·사망, 맵 로드 이벤트 구독 해제
        private void OnDisable()
        {
            _ball.Cleared -= HandleBallCleared;
            _ball.Died -= HandleBallDied;
            _mapLoader.MapLoaded -= HandleMapLoaded;
        }

        // 열린 맵 씬, GameManager의 선택 맵, 인스펙터의 에디터용 맵 순으로 첫 맵을 불러온다
        private void Start()
        {
            GameManager gameManager = GameManager.Instance;
            int world = gameManager != null ? gameManager.SelectedWorld : _editorWorld;
            int map = gameManager != null ? gameManager.SelectedMap : _editorMap;

            _mapLoader.LoadInitialMap(world, map);
        }

        // 맵을 교체하는 동안 현재 상태를 종료하고 상태 없음으로 둔다
        private void ExitStateForLoading()
        {
            if (_currentState != null) _currentState.Exit();
            _currentState = null;
        }

        // 현재 상태를 종료하고 새 상태로 진입한다
        private void ChangeState(InGameState next)
        {
            if (_currentState == next) return;

            if (_currentState != null) _currentState.Exit();
            _currentState = next;
            _currentState.Enter();
            StateChanged?.Invoke(_currentState);
        }

        // 공의 출발 방향을 정하고 공의 방향 화살표를 갱신한다 (편집 상태에서만)
        public void SetStartDirection(Vector2Int direction)
        {
            if (_currentState != _editState) return;

            StartDirection = direction;
            _ball.SetFacing(StartDirection);
        }

        // 실행 상태로 전환한다
        public void Run()
        {
            if (_currentState != _editState || _mapLoader.CurrentMap == null) return;
            ChangeState(_runState);
        }

        // 공을 스폰 위치로, 맵을 런 이전 상태로 되돌리고 편집 상태로 돌아간다
        public void Stop()
        {
            if (_currentState == null || _currentState == _editState) return;

            if (IsPaused) SetPaused(false);
            _ball.Stop();
            if (_mapLoader.CurrentMap != null) _mapLoader.CurrentMap.RestoreRunState();
            ChangeState(_editState);
        }

        // 배치한 오브젝트를 모두 초기화한다 (편집 상태에서만)
        public void ResetPlacements()
        {
            if (_currentState == _editState) _placementController.ResetAll();
        }

        // 일시정지 여부를 바꾼다
        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            _ball.SetPaused(paused);
        }

        // 다음 맵 씬으로 교체한다 (로드가 끝나면 편집 상태로 돌아간다)
        public void GoToNextMap()
        {
            if (!_mapLoader.HasNextMap() || _mapLoader.IsLoading) return;

            Stop();
            ExitStateForLoading();
            _mapLoader.LoadNextMap();
        }

        // 현재 월드의 맵 선택 화면으로 나간다
        public void ExitToMapSelect()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.ReturnToMapSelect(_mapLoader.CurrentWorld);
            else Debug.Log("[InGame] GameManager가 없어 맵 선택 화면으로 나갈 수 없습니다. (InGame 씬 단독 실행)");
        }

        // ClearState가 진입 시 호출해 Cleared 이벤트를 발생시킨다
        public void NotifyCleared()
        {
            Cleared?.Invoke();
        }

        // 공이 맵의 목표 개수만큼 별을 얻으면 클리어를 보고하고 클리어 상태로 전환한다
        private void HandleBallCleared()
        {
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.ReportClear(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex);
            ChangeState(_clearState);
        }

        // 공 사망 연출이 끝나면 Stop을 재사용해 공을 스폰 위치로, 맵을 런 이전 상태로 되돌린다
        private void HandleBallDied()
        {   
            Stop();
        }

        // 새 맵을 배치 대상으로 넘기고, 선택 맵을 갱신하고, 편집 상태로 들어간다
        private void HandleMapLoaded(MapRoot map)
        {
            _placementController.SetMap(map);
            _ball.SetFacing(StartDirection);

            GameManager gameManager = GameManager.Instance;
            if (gameManager != null) gameManager.UpdateSelectedMap(_mapLoader.CurrentWorld, _mapLoader.CurrentMapIndex);
            ChangeState(_editState);
        }
    }
}