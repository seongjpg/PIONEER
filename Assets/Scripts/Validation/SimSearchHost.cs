// 역할: 시뮬레이터 탐색을 에디터 안 백그라운드 스레드에서 실행하고, 끝날 때까지 진행 상황을 알린다.
// 의존: Pioneer.Validation.Sim(SimSearch·SimModel), ValidationModels(ValidationJob·ValidationPaths)
// 비고: 에디터 전용. 코루틴으로 프레임마다 진행 상황을 확인하므로 플레이 모드가 멈추지 않는다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Pioneer.Validation.Sim;
using UnityEngine;

namespace Pioneer.Validation
{
    // 시뮬레이터 탐색 실행기
    public class SimSearchHost
    {
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();

        public SimSearchResult Result { get; private set; }
        public string EngineLabel { get; private set; } = string.Empty;
        public string CasesPath { get; private set; } = string.Empty;
        public readonly List<string> Notes = new List<string>();

        // 진행 중인 탐색을 멈춘다 (세션이 파괴될 때 등)
        public void Cancel()
        {
            _cancel.Cancel();
        }

        public IEnumerator Run(SimMap map, ValidationJob job, Action<string> reportProgress)
        {
            string folder = ValidationPaths.WorkFolder;
            Directory.CreateDirectory(folder);
            string stem = Path.GetFileNameWithoutExtension(job.ResultPath);
            if (string.IsNullOrEmpty(stem)) stem = "sim";
            CasesPath = Path.Combine(folder, stem + "_sim_cases.txt");

            var request = new SimSearchRequest
            {
                MaxRuns = Math.Max(1, job.SimMaxRuns),
                MaxCells = Math.Max(1, job.MaxCells),
                StopAtSecondSolution = job.StopAtSecondSolution,
                RandomCount = Math.Max(0, job.RandomCheckCount),
                RandomSeed = job.RandomSeed,
                NearMissCount = 20,
                CasesPath = CasesPath,
            };

            EngineLabel = "시뮬레이터";
            var search = new SimSearch(map, request, _cancel.Token);
            SimSearchResult result = null;
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { result = search.Execute(); }
                catch (Exception error) { failure = error; }
            })
            { IsBackground = true, Name = "PioneerSimHost" };
            thread.Start();

            float lastReport = 0f;
            while (thread.IsAlive)
            {
                if (Time.realtimeSinceStartup - lastReport > 0.25f)
                {
                    lastReport = Time.realtimeSinceStartup;
                    reportProgress?.Invoke($"{job.SceneName}: 시뮬레이터 런 {search.RunCount:N0} / 한도 {request.MaxRuns:N0}, 정답 {search.SolutionCount}개");
                }
                yield return null;
            }

            if (failure != null) result = new SimSearchResult { Error = failure.GetType().Name + ": " + failure.Message };
            Result = result ?? new SimSearchResult { Error = "시뮬레이터 결과가 없습니다." };
        }
    }
}
#endif