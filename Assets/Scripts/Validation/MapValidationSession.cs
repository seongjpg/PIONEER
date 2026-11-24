// 역할: 지정된 맵 씬 하나를 검증한다. 인게임 use case 검사(탐색 전) → 정답 탐색(가속) → 결정성 검사 → use case 검사(탐색 후) 순으로
//       진행하고, 정답이 정확히 하나면 통과, 없거나 2개 이상이면 불통과로 판정한다.
// 의존: InGameManager·EditState(UI), MapRoot·PlacementInventory·PlaceableTile(Objects), BallController(Ball), ReverseBallController,
//       RunTraceRecorder·ContactProbe·MapRunExecutor·SolutionSearch·InGameUseCaseChecks, ValidationSessionBase
// 비고: 에디터 전용. 맵 씬을 단독으로 Play하면 MapSceneBootstrap이 InGame 씬을 붙이고, MapLoader가 열린 맵 씬을 찾아
//       스폰 칸을 정한다. 이 경로가 실패하면(Build Settings 누락, MapContainer 미등록) 오류로 끝낸다.
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.ReverseBall;
using Pioneer.UI;
using UnityEngine;

namespace Pioneer.Validation
{
    // 맵 씬 검증 세션
    public class MapValidationSession : ValidationSessionBase
    {
        private const float MapLoadTimeout = 20f;
        private const int MaxDeterminismTargets = 3;
        private const int NearMissCount = 20;

        private InGameManager _manager;
        private MapRoot _map;
        private RunTraceRecorder _recorder;
        private MapRunExecutor _executor;

        protected override IEnumerator Body()
        {
            ReportProgress($"{Job.SceneName}: 맵 로드 대기");
            bool loaded = false;
            yield return ValidationUtil.WaitUntil(IsMapReady, MapLoadTimeout, ok => loaded = ok);
            if (!loaded)
            {
                Result.Verdict = MapVerdict.Error;
                Result.Error = "맵을 불러오지 못했습니다. InGame 씬이 Build Settings에 있는지, 이 맵 씬이 MapContainer(InGame의 MapLoader 대체 컨테이너)에 등록돼 있는지 확인하세요.";
                yield break;
            }

            if (!string.Equals(_map.gameObject.scene.path, Job.ScenePath, System.StringComparison.OrdinalIgnoreCase))
            {
                Result.Verdict = MapVerdict.Error;
                Result.Error = $"지정한 씬({Job.ScenePath})이 아닌 맵({_map.gameObject.scene.path})이 열려 검증하지 않습니다.";
                yield break;
            }

            // 검증 대상은 씬에 하나뿐인 맵(MapRoot와 그 MapGrid)이어야 한다
            int mapCount = 0;
            foreach (MapRoot root in FindObjectsByType<MapRoot>(FindObjectsSortMode.None))
            {
                if (root.gameObject.scene == _map.gameObject.scene) mapCount++;
            }
            if (mapCount != 1)
            {
                Result.Verdict = MapVerdict.Error;
                Result.Error = $"맵 씬에 MapRoot(MapGrid)가 {mapCount}개 있습니다. 씬마다 정확히 1개여야 검증합니다.";
                yield break;
            }

            Prepare();

            var checks = new InGameUseCaseChecks(Result, _manager, _map, _executor);
            if (Job.RunInGameUseCases)
            {
                ReportProgress($"{Job.SceneName}: 인게임 use case 검사");
                yield return checks.RunBeforeSearch();
            }

            ReportProgress($"{Job.SceneName}: 정답 탐색 시작");
            TimeAcceleration.Begin(Job.TimeScale);
            var search = new SolutionSearch(_executor, _map, Job, Result, ReportProgress);
            yield return search.Execute();

            ReportProgress($"{Job.SceneName}: 결정성 검사");
            yield return CheckDeterminism();
            TimeAcceleration.End();

            CollectNearMisses();
            DecideVerdict();

            if (Job.RunInGameUseCases)
            {
                ReportProgress($"{Job.SceneName}: 실패·클리어 판정 검사");
                yield return checks.RunAfterSearch(Result.AllCases, Result.Solutions, ApplyCase);
            }

            yield return _executor.EnsureEditState();
            _map.RemoveAllPlaced();
        }

        // InGame이 붙고 맵이 연결돼 편집 상태가 됐는지
        private bool IsMapReady()
        {
            if (_manager == null) _manager = FindFirstObjectByType<InGameManager>();
            if (_manager == null || _manager.MapLoader == null || _manager.MapLoader.CurrentMap == null) return false;
            _map = _manager.MapLoader.CurrentMap;
            return _manager.CurrentState is EditState;
        }

        // 기록기·접촉 감지기를 붙이고, 인벤토리와 스폰 칸을 결과에 적는다
        private void Prepare()
        {
            _recorder = gameObject.AddComponent<RunTraceRecorder>();
            AttachProbe(_manager.Ball.gameObject);
            foreach (ReverseBallController reverse in FindObjectsByType<ReverseBallController>(FindObjectsSortMode.None))
                AttachProbe(reverse.gameObject);
            _executor = new MapRunExecutor(_manager, _map, _recorder);

            Result.SpawnCell = ValidationUtil.CellText(_map.MapGrid.SpawnCell);
            PlacementInventory inventory = _map.Inventory;
            var seen = new HashSet<PlaceableTile>();
            if (inventory == null) return;
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlaceableTile tile = inventory.Slots[i].Tile;
                if (tile == null || !seen.Add(tile)) continue;
                Result.Inventory.Add(new InventoryRecord { TileName = tile.name, Count = inventory.GetRemaining(tile) });
            }
        }

        private void AttachProbe(GameObject target)
        {
            ContactProbe probe = target.GetComponent<ContactProbe>();
            if (probe == null) probe = target.AddComponent<ContactProbe>();
            probe.Recorder = _recorder;
        }

        // 기록된 경우를 맵에 다시 배치하고 출발 방향을 맞춘다
        private IEnumerator ApplyCase(CaseRecord record)
        {
            yield return _executor.EnsureEditState();
            _map.RemoveAllPlaced();
            yield return null;
            foreach (PlacementRecord placement in record.Placements)
            {
                PlaceableTile tile = FindTile(placement.TileName);
                if (tile == null || !_map.TryPlace(tile, placement.Cell))
                    Debug.LogWarning($"[MapValidator] 배치를 재현하지 못했습니다: {placement}");
            }
            _manager.SetStartDirection(DirectionNames.FromName(record.Direction));
            yield return null;
        }

        private PlaceableTile FindTile(string tileName)
        {
            PlacementInventory inventory = _map.Inventory;
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlaceableTile tile = inventory.Slots[i].Tile;
                if (tile != null && tile.name == tileName) return tile;
            }
            return null;
        }

        // NFR: 같은 배치 N회 런 결과 100% 일치 + 가속 실행과 실제 속도 실행 결과 일치
        private IEnumerator CheckDeterminism()
        {
            var targets = new List<CaseRecord>();
            for (int i = 0; i < Result.Solutions.Count && targets.Count < MaxDeterminismTargets; i++) targets.Add(Result.Solutions[i]);
            if (targets.Count == 0 && Result.AllCases.Count > 0) targets.Add(Result.AllCases[0]);
            if (targets.Count == 0)
            {
                Result.AddUseCase("인게임", "런 실행", $"NFR: 같은 배치 {Job.DeterminismRepeats}회 런 결과 100% 일치", CheckStatus.Skip, "실행한 경우가 없습니다.");
                yield break;
            }

            int repeats = Mathf.Max(2, Job.DeterminismRepeats);
            for (int t = 0; t < targets.Count; t++)
            {
                CaseRecord target = targets[t];
                yield return ApplyCase(target);
                var cells = new List<Vector3Int>();
                foreach (PlacementRecord placement in target.Placements) cells.Add(placement.Cell);
                Vector2Int direction = DirectionNames.FromName(target.Direction);

                string first = null;
                int same = 0;
                string firstOutcome = null;
                for (int i = 0; i < repeats; i++)
                {
                    RunResult run = null;
                    yield return _executor.Run(direction, cells, Job.MaxCells, value => run = value);
                    if (first == null)
                    {
                        first = run.Signature;
                        firstOutcome = run.Outcome;
                    }
                    if (run.Signature == first) same++;
                }
                Result.AddUseCase("인게임", "런 실행", $"NFR: 같은 배치 {repeats}회 런 결과 100% 일치", same == repeats,
                    $"경우 #{target.Index} ({target.Direction}, {target.PlacementText()}): {same}/{repeats}회 일치, 결과 {firstOutcome}");

                // 검증기 자체 확인: 가속해도 결과가 같은지 (첫 대상만, 실제 속도로 한 번)
                if (t == 0)
                {
                    TimeAcceleration.End();
                    RunResult normal = null;
                    yield return _executor.Run(direction, cells, Job.MaxCells, value => normal = value);
                    TimeAcceleration.Begin(Job.TimeScale);
                    Result.AddUseCase("검증기", "가속 실행", "가속 실행과 실제 속도 실행의 결과 일치", normal.Signature == first,
                        $"경우 #{target.Index}: 실제 속도 결과 {normal.Outcome}");
                }
            }

            yield return _executor.EnsureEditState();
            _map.RemoveAllPlaced();
            yield return null;
        }

        // 정답이 아닌 경우 중 별을 가장 많이 모은 경우(근접 실패)를 고른다
        private void CollectNearMisses()
        {
            var candidates = new List<CaseRecord>();
            foreach (CaseRecord record in Result.AllCases)
            {
                if (!record.IsSolution && record.Stars > 0) candidates.Add(record);
            }
            candidates.Sort((a, b) =>
            {
                int compare = b.Stars.CompareTo(a.Stars);
                return compare != 0 ? compare : a.Placements.Count.CompareTo(b.Placements.Count);
            });
            for (int i = 0; i < candidates.Count && i < NearMissCount; i++) Result.NearMisses.Add(candidates[i]);
        }

        // 정답 수로 판정한다
        private void DecideVerdict()
        {
            if (Result.SolutionCount >= 2)
            {
                Result.Verdict = MapVerdict.MultipleSolutions;
                Result.VerdictReason = Result.SearchCompleted
                    ? $"정답 {Result.SolutionCount}개"
                    : $"탐색 중 정답 {Result.SolutionCount}개를 찾아 멈춤 (실제로는 더 있을 수 있음)";
            }
            else if (!Result.SearchCompleted)
            {
                Result.Verdict = MapVerdict.Undecided;
                Result.VerdictReason = $"런 {Result.RunCount}회(한도 {Job.MaxRuns})에서 멈춤, 그때까지 정답 {Result.SolutionCount}개. 한도를 올려 다시 검증하세요.";
            }
            else if (Result.SolutionCount == 0)
            {
                Result.Verdict = MapVerdict.NoSolution;
                Result.VerdictReason = $"런 {Result.RunCount}회를 모두 실행했지만 정답이 없습니다.";
            }
            else
            {
                Result.Verdict = MapVerdict.Pass;
                Result.VerdictReason = $"런 {Result.RunCount}회 중 정답 1개";
            }
        }
    }
}
#endif