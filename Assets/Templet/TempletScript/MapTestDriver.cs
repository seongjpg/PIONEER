// 역할: UI 없이 템플릿 스크립트의 작동을 보여주기 위한 스크립트. 1번 키는 브론즈 별 바로 아래에 벽 배치, Enter는 런·정지 전환이다.
// 의존: MapRoot·PlaceableTile(Objects), BallController(Ball), StarObject(Test)
// UI 구현 이전에 플레이테스트 용 스크립트입니다
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.Templet
{
    // 맵 1-6 시범 구동기
    public class MapTestDriver : MonoBehaviour
    {
        [SerializeField] private MapRoot _map;
        [SerializeField] private BallController _ball;
        [SerializeField] private PlaceableTile _wallTile;
        [SerializeField] private Vector3Int _spawnCell = new Vector3Int(4, 0, 0);
        [SerializeField] private bool _playOnStart;

        internal bool PlayOnStart => _playOnStart;

        private static readonly Vector2Int StartDirection = Vector2Int.down;

        private bool _isRunPhase;
        
        // 공을 스폰 칸에 두고 공 이벤트를 구독한다
        private void OnEnable()
        {
            _ball.SetSpawn(_map.MapGrid, _spawnCell);
            _ball.Cleared += HandleCleared;
            _ball.Died += HandleDied;
            _ball.Model.StarCollected += HandleStarCollected;
            Debug.Log("1: 브론즈 아래에 벽 배치 / Enter: 런·정지");
        }

        private void Start()
        {
            if (_playOnStart) StartRun();
        }

        // 구독을 해제한다
        private void OnDestroy()
        {
            if (_ball == null) return;
            _ball.Cleared -= HandleCleared;
            _ball.Died -= HandleDied;
            if (_ball.Model != null) _ball.Model.StarCollected -= HandleStarCollected;
        }

        // 키 입력을 읽는다
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) PlaceBelowBronze();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ToggleRun();
        }

        // 브론즈 별 바로 아래 칸에 벽을 배치한다
        private void PlaceBelowBronze()
        {
            if (_isRunPhase)
            {
                Debug.Log("실행 중에는 배치할 수 없습니다. Enter로 먼저 정지하세요.");
                return;
            }

            StarObject bronze = FindBronze();
            if (bronze == null)
            {
                Debug.LogWarning("브론즈 별을 찾지 못했습니다. 타일이 칠해졌는지 확인하세요.");
                return;
            }

            Vector3Int cell = bronze.Cell + Vector3Int.down;
            bool placed = _map.TryPlace(_wallTile, cell);
            Debug.Log($" 벽 배치 {cell}: {(placed ? "성공" : "실패")}, 남은 수량 {_map.Inventory.GetRemaining(_wallTile)}");
        }

        // 편집 중이면 런을 시작하고, 런 중이거나 끝났으면 정지한다
        private void ToggleRun()
        {
            if (_isRunPhase) StopRun("정지");
            else StartRun();
        }

        // 맵 상태를 저장하고 공을 아래로 출발시킨다
        private void StartRun()
        {
            _map.SaveRunState();
            _ball.Launch(StartDirection);
            _isRunPhase = true;
            Debug.Log(" 런 시작");
        }

        // 공을 스폰 위치로, 맵을 런 이전 상태로 되돌린다
        private void StopRun(string reason)
        {   
            _ball.Stop();
            _map.RestoreRunState();
            _isRunPhase = false;
            Debug.Log($" {reason} → 편집 상태");
        }

        // 별 획득을 기록한다
        private void HandleStarCollected(int tier)
        {
            Debug.Log($" 별 획득: {tier} ({_ball.Model.CollectedCount}/3)");
        }

        // 클리어를 기록한다 (공은 그 자리에 멈추고, Enter로 정지·복원)
        private void HandleCleared()
        {
            Debug.Log(" 클리어! Enter를 누르면 정지하고 편집 상태로 돌아갑니다.");
        }

        // 사망 연출이 끝나면 정지를 재사용한다
        private void HandleDied()
        {
            StopRun("사망");
        }

        // 씬에서 브론즈 별을 찾는다 (테스트 전용이라 입력 시점에만 검색한다)
        private static StarObject FindBronze()
        {
            StarObject[] stars = FindObjectsByType<StarObject>(FindObjectsSortMode.None);
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i].Tier == 1) return stars[i];
            }
            return null;
        }
    }
}
