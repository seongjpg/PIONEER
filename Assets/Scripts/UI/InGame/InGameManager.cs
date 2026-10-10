// 역할: 편집·실행·클리어 상태를 전환하고 런·정지·클리어·맵 이동 흐름을 총괄한다.
// 의존: InGameState·EditState·RunState·ClearState, MapLoader, PlacementController, BallController(Ball), GameManager
// 비고: 클리어는 Cleared 이벤트로 알리고, UI는 InGameUIController가 구독해 처리한다.
using System;
using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.UI
{
    // InGame 흐름 총괄과 상태 머신
    public class InGameManager : MonoBehaviour
    {
        [SerializeField] private MapLoader _mapLoader;
        [SerializeField] private PlacementController _placementController;
        [SerializeField] private BallController _ball;

        private InGameState _currentState;
        private EditState _editState;
        private RunState _runState;
        private ClearState _clearState;

        public event Action<InGameState> StateChanged;
        public event Action Cleared;

        public InGameState CurrentState => _currentState;
        public Vector2Int StartDirection { get; private set; }
        public bool IsPaused { get; private set; }
        public MapLoader MapLoader => _mapLoader;
        public PlacementController PlacementController => _placementController;
        public BallController Ball => _ball;

        // 상태 객체 생성과 참조 캐싱
        private void Awake() { }

        // 공 클리어·사망 이벤트 구독
        private void OnEnable() { }

        // 공 클리어·사망 이벤트 구독 해제
        private void OnDisable() { }

        // GameManager의 선택 맵을 불러오고 편집 상태로 시작한다
        private void Start() { }

        // 현재 상태를 종료하고 새 상태로 진입한다
        private void ChangeState(InGameState next) => throw new NotImplementedException();

        // 공의 출발 방향을 정한다
        public void SetStartDirection(Vector2Int direction) => throw new NotImplementedException();

        // 실행 상태로 전환한다
        public void Run() => throw new NotImplementedException();

        // 실행을 멈추고 편집 상태로 돌아간다
        public void Stop() => throw new NotImplementedException();

        // 배치한 오브젝트를 모두 초기화한다
        public void ResetPlacements() => throw new NotImplementedException();

        // 일시정지 여부를 바꾼다
        public void SetPaused(bool paused) => throw new NotImplementedException();

        // 다음 맵으로 이동하고 편집 상태로 돌아간다
        public void GoToNextMap() => throw new NotImplementedException();

        // 현재 월드의 맵 선택 화면으로 나간다
        public void ExitToMapSelect() => throw new NotImplementedException();

        // ClearState가 진입 시 호출해 Cleared 이벤트를 발생시킨다
        public void NotifyCleared() => throw new NotImplementedException();

        // 공이 별 3개를 모두 얻으면 클리어를 보고하고 클리어 상태로 전환한다
        private void HandleBallCleared() => throw new NotImplementedException();

        // 공 사망 연출이 끝나면 Stop을 재사용해 공을 스폰 위치로, 맵을 런 이전 상태로 되돌린다
        private void HandleBallDied() => throw new NotImplementedException();
    }
}
