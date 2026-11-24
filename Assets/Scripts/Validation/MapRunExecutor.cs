// 역할: 현재 맵 배치 그대로 출발 방향 하나로 런을 1회 실행하고, 결과(클리어·사망·미종료)와 추적 기록을 돌려준다.
// 의존: InGameManager·EditState(UI), BallController, MapRoot, RunTraceRecorder
// 비고: 에디터 전용. 실제 게임과 같은 경로(InGameManager.Run → RunState → BallController.Launch, 정지는 InGameManager.Stop)를 쓴다.
//       배치를 바꾼 직후에는 지운 오브젝트가 프레임 끝에 파괴되므로 한 프레임 기다린 뒤 실행한다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;

namespace Pioneer.Validation
{
    // 런 1회 결과
    public class RunResult
    {
        public string Outcome;
        public int Stars;
        public float CellsTravelled;
        public List<Vector3Int> Trace = new List<Vector3Int>();
        public Dictionary<Vector3Int, int> TraceIndex = new Dictionary<Vector3Int, int>();
        public HashSet<GridObject> Contacted = new HashSet<GridObject>();
        public List<GridObject> Placed = new List<GridObject>();
        public string Signature;
        public string Error;

        public int IndexOf(Vector3Int cell)
        {
            cell.z = 0;
            return TraceIndex.TryGetValue(cell, out int index) ? index : -1;
        }
    }

    // 런 1회 실행기
    public class MapRunExecutor
    {
        // 실제 시간 안전장치 (스텝 상한이 먼저 걸리는 것이 정상)
        private const float HardTimeoutSeconds = 120f;

        private readonly InGameManager _manager;
        private readonly BallController _ball;
        private readonly MapRoot _map;
        private readonly RunTraceRecorder _recorder;
        private readonly float _stepDistance;
        private readonly int _deathSteps;

        public MapRunExecutor(InGameManager manager, MapRoot map, RunTraceRecorder recorder)
        {
            _manager = manager;
            _ball = manager.Ball;
            _map = map;
            _recorder = recorder;
            float cellsPerSecond = ValidationUtil.HasField(_ball, "_cellsPerSecond") ? ValidationUtil.GetField<float>(_ball, "_cellsPerSecond") : 7.5f;
            _stepDistance = Mathf.Max(0.001f, cellsPerSecond * Time.fixedDeltaTime);
            _deathSteps = ValidationUtil.HasField(_ball, "_deathEffectSteps") ? ValidationUtil.GetField<int>(_ball, "_deathEffectSteps") : 25;
        }

        public BallController Ball => _ball;

        // 플레이어가 놓은 칸들의 GridObject를 찾는다
        public List<GridObject> ResolvePlaced(IReadOnlyList<Vector3Int> cells)
        {
            var placed = new List<GridObject>();
            for (int i = 0; i < cells.Count; i++)
            {
                GridObject gridObject = _map.GetObjectAt(cells[i]);
                if (gridObject != null && gridObject.IsPlacedByPlayer) placed.Add(gridObject);
            }
            return placed;
        }

        // 편집 상태로 돌아간다 (실행·클리어 상태면 정지)
        public IEnumerator EnsureEditState()
        {
            if (!(_manager.CurrentState is EditState)) _manager.Stop();
            _ball.SetPaused(false);
            yield return null;
        }

        // 지금 배치로 런을 실행한다. placedCells는 이번 경우의 배치 칸
        public IEnumerator Run(Vector2Int direction, IReadOnlyList<Vector3Int> placedCells, int maxCells, Action<RunResult> done)
        {
            var result = new RunResult();
            yield return EnsureEditState();

            if (!(_manager.CurrentState is EditState))
            {
                result.Error = "편집 상태로 돌아가지 못해 런을 시작하지 못했습니다.";
                result.Outcome = RunOutcome.Timeout;
                done(result);
                yield break;
            }

            _manager.SetStartDirection(direction);
            result.Placed = ResolvePlaced(placedCells);

            bool cleared = false;
            bool died = false;
            Action onCleared = () => { cleared = true; _recorder.StopRecording(); };
            Action onDeathStarted = () => _recorder.StopRecording();
            Action onDied = () => died = true;
            _ball.Cleared += onCleared;
            _ball.Model.Died += onDeathStarted;
            _ball.Died += onDied;

            try
            {
                _recorder.Begin(_map, _ball, result.Placed, maxCells, _stepDistance, _deathSteps + 50);
                _manager.Run();
            }
            catch (Exception)
            {
                _ball.Cleared -= onCleared;
                _ball.Model.Died -= onDeathStarted;
                _ball.Died -= onDied;
                throw;
            }

            float start = Time.realtimeSinceStartup;
            bool hardTimeout = false;
            while (!cleared && !died && !_recorder.Capped)
            {
                if (Time.realtimeSinceStartup - start > HardTimeoutSeconds)
                {
                    hardTimeout = true;
                    break;
                }
                yield return null;
            }

            _recorder.StopRecording();
            _ball.Cleared -= onCleared;
            _ball.Model.Died -= onDeathStarted;
            _ball.Died -= onDied;

            result.Stars = _ball.Model.CollectedCount;
            result.CellsTravelled = _recorder.CellsTravelled;
            result.Outcome = cleared ? RunOutcome.Clear : died ? RunOutcome.Died : RunOutcome.Timeout;
            if (hardTimeout) result.Error = $"실제 시간 {HardTimeoutSeconds:0}초 안에 끝나지 않았습니다.";

            IReadOnlyList<Vector3Int> order = _recorder.Order;
            for (int i = 0; i < order.Count; i++)
            {
                result.Trace.Add(order[i]);
                result.TraceIndex[order[i]] = i;
            }
            foreach (GridObject contacted in _recorder.Contacted)
            {
                if (contacted != null) result.Contacted.Add(contacted);
            }
            result.Signature = BuildSignature(result);

            // 사망은 InGameManager가 이미 정지했다. 클리어·미종료는 여기서 정지해 맵을 런 이전으로 되돌린다
            yield return EnsureEditState();
            done(result);
        }

        // 같은 배치의 결과가 같은지 비교하기 위한 요약 문자열
        private static string BuildSignature(RunResult result)
        {
            var builder = new StringBuilder();
            builder.Append(result.Outcome).Append('|').Append(result.Stars).Append('|')
                .Append(result.CellsTravelled.ToString("0.00")).Append('|');
            for (int i = 0; i < result.Trace.Count; i++)
            {
                Vector3Int cell = result.Trace[i];
                builder.Append(cell.x).Append(',').Append(cell.y).Append(';');
            }
            var contacted = new List<string>();
            foreach (GridObject gridObject in result.Contacted) contacted.Add($"{gridObject.Cell.x},{gridObject.Cell.y}");
            contacted.Sort(StringComparer.Ordinal);
            builder.Append('|').Append(string.Join(";", contacted));
            return builder.ToString();
        }
    }
}
#endif