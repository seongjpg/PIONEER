// 역할: 경로 기반 탐색으로 배치 경우를 만들어 모두 실행하고, 정답(클리어 + 놓은 오브젝트가 모두 실제로 상호작용)을 모은다.
// 의존: MapRunExecutor·RunResult, MapRoot·MapGrid·PlacementInventory·PlaceableTile, ValidationModels
// 비고: 에디터 전용.
//   탐색 방법: 출발 방향 4가지마다 빈 배치에서 시작해 런을 실행하고, 그 런의 추적 칸 중 "마지막으로 놓은 오브젝트의 칸보다 뒤에
//   처음 기록된 칸"에만 다음 오브젝트를 하나 더 놓아 본다(남은 수량이 있는 모든 종류).
//   근거: 어떤 배치든 상호작용한 오브젝트를 처음 닿은 순서대로 하나씩 놓아 가면, 앞 단계의 런은 다음 오브젝트에 닿기 전까지
//   최종 런과 똑같이 진행되므로 다음 오브젝트의 칸이 반드시 앞 단계의 추적에 나타난다. 그래서 상호작용한 오브젝트로만 된
//   배치는 하나도 빠지지 않고 정확히 한 번씩 만들어진다. 아무것도 닿지 않는 칸에 놓은 배치는 정답에서 빼기로 했으므로 만들지 않는다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.Validation
{
    // 정답 탐색기
    public class SolutionSearch
    {
        private readonly MapRunExecutor _executor;
        private readonly MapRoot _map;
        private readonly ValidationJob _job;
        private readonly ValidationResult _result;
        private readonly Action<string> _reportProgress;

        private readonly List<PlaceableTile> _tiles = new List<PlaceableTile>();
        private readonly List<Vector3Int> _cells = new List<Vector3Int>();
        private readonly List<PlaceableTile> _cellTiles = new List<PlaceableTile>();
        private readonly HashSet<string> _visited = new HashSet<string>();
        private int _totalCount;
        private bool _limitHit;
        private bool _stopEarly;
        private float _lastProgressTime;

        public SolutionSearch(MapRunExecutor executor, MapRoot map, ValidationJob job, ValidationResult result, Action<string> reportProgress)
        {
            _executor = executor;
            _map = map;
            _job = job;
            _result = result;
            _reportProgress = reportProgress;
        }

        // 런 수 한도에 걸려 탐색을 다 못 했는지
        public bool LimitHit => _limitHit;

        // 탐색 전체를 실행한다
        public IEnumerator Execute()
        {
            CollectTiles();
            _map.RemoveAllPlaced();
            yield return null;

            foreach (Vector2Int direction in DirectionNames.All)
            {
                yield return Explore(direction, null);
                if (_limitHit || _stopEarly) break;
            }

            _result.SearchCompleted = !_limitHit && !_stopEarly;
            _map.RemoveAllPlaced();
            yield return null;
        }

        // 인벤토리의 배치 오브젝트 종류(중복 제거)와 전체 개수를 모은다
        private void CollectTiles()
        {
            _tiles.Clear();
            _totalCount = 0;
            PlacementInventory inventory = _map.Inventory;
            if (inventory == null) return;

            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlaceableTile tile = inventory.Slots[i].Tile;
                if (tile == null || _tiles.Contains(tile)) continue;
                _tiles.Add(tile);
            }
            _tiles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < _tiles.Count; i++) _totalCount += inventory.GetRemaining(_tiles[i]);
        }

        // 지금 배치로 런을 실행하고, 결과를 기록한 뒤 다음 오브젝트를 놓아 본다
        private IEnumerator Explore(Vector2Int direction, Vector3Int? lastCell)
        {
            if (_result.RunCount >= _job.MaxRuns)
            {
                _limitHit = true;
                yield break;
            }
            if (_stopEarly) yield break;
            if (!_visited.Add(BuildKey(direction))) yield break;

            RunResult run = null;
            yield return _executor.Run(direction, _cells, _job.MaxCells, value => run = value);
            _result.RunCount++;
            CaseRecord record = Record(direction, run);
            ReportProgress();

            if (_job.StopAtSecondSolution && _result.SolutionCount >= 2)
            {
                _stopEarly = true;
                yield break;
            }
            if (_cells.Count >= _totalCount) yield break;

            int start = 0;
            if (lastCell.HasValue)
            {
                int index = run.IndexOf(lastCell.Value);
                if (index < 0)
                {
                    // 앞 단계 추적에 있던 칸이 이번 추적에 없으면 근거가 깨진 것이므로 더 놓지 않고 기록만 남긴다
                    record.Note = AppendNote(record.Note, "마지막 배치 칸이 추적에 없어 더 놓지 않음");
                    yield break;
                }
                start = index + 1;
            }

            var candidates = new List<Vector3Int>();
            for (int i = start; i < run.Trace.Count; i++)
            {
                if (_map.MapGrid.CanPlace(run.Trace[i])) candidates.Add(run.Trace[i]);
            }

            for (int c = 0; c < candidates.Count; c++)
            {
                Vector3Int cell = candidates[c];
                for (int t = 0; t < _tiles.Count; t++)
                {
                    PlaceableTile tile = _tiles[t];
                    if (_map.Inventory.GetRemaining(tile) <= 0) continue;
                    if (!_map.TryPlace(tile, cell)) continue;

                    _cells.Add(cell);
                    _cellTiles.Add(tile);
                    yield return Explore(direction, cell);
                    _cells.RemoveAt(_cells.Count - 1);
                    _cellTiles.RemoveAt(_cellTiles.Count - 1);
                    _map.TryRemove(cell, out _);

                    if (_limitHit || _stopEarly) yield break;
                }
            }
        }

        // 런 결과를 경우 기록으로 남기고, 정답이면 정답 목록에 넣는다
        private CaseRecord Record(Vector2Int direction, RunResult run)
        {
            var record = new CaseRecord
            {
                Index = _result.AllCases.Count + 1,
                SceneName = _result.SceneName,
                Direction = DirectionNames.ToName(direction),
                Outcome = run.Outcome,
                Stars = run.Stars,
                CellsTravelled = run.CellsTravelled,
                Note = run.Error,
            };

            bool allInteracted = true;
            for (int i = 0; i < _cells.Count; i++)
            {
                GridObject placed = _map.GetObjectAt(_cells[i]);
                bool interacted = placed != null && run.Contacted.Contains(placed);
                allInteracted &= interacted;
                record.Placements.Add(PlacementRecord.Create(_cells[i], _cellTiles[i].name, interacted));
            }
            record.AllInteracted = allInteracted;
            record.IsSolution = run.Outcome == RunOutcome.Clear && allInteracted;
            if (run.Outcome == RunOutcome.Clear && !allInteracted)
                record.Note = AppendNote(record.Note, "클리어했지만 쓰이지 않은 배치 오브젝트가 있어 정답에서 제외");

            _result.AllCases.Add(record);
            if (record.IsSolution)
            {
                _result.Solutions.Add(record);
                _result.SolutionCount = _result.Solutions.Count;
            }
            return record;
        }

        // 출발 방향 + 정렬한 배치로 경우를 구분하는 키
        private string BuildKey(Vector2Int direction)
        {
            var parts = new List<string>();
            for (int i = 0; i < _cells.Count; i++) parts.Add($"{_cells[i].x},{_cells[i].y}:{_cellTiles[i].name}");
            parts.Sort(StringComparer.Ordinal);
            var builder = new StringBuilder(DirectionNames.ToName(direction));
            for (int i = 0; i < parts.Count; i++) builder.Append('|').Append(parts[i]);
            return builder.ToString();
        }

        private void ReportProgress()
        {
            if (Time.realtimeSinceStartup - _lastProgressTime < 0.25f) return;
            _lastProgressTime = Time.realtimeSinceStartup;
            _reportProgress?.Invoke($"{_result.SceneName}: 런 {_result.RunCount} / 한도 {_job.MaxRuns}, 정답 {_result.SolutionCount}개");
        }

        private static string AppendNote(string note, string addition)
        {
            return string.IsNullOrEmpty(note) ? addition : note + " / " + addition;
        }
    }
}
#endif