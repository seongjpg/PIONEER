// 역할: 지정한 씬마다 플레이 모드를 한 번씩 열어 검증 작업을 차례로 실행하고, 결과를 모아 testLog.txt를 쓴다.
//       시작 전에 저장 데이터(progress.json·볼륨 PlayerPrefs)와 열린 씬 구성을 저장해 두고, 끝나면 되돌린다.
// 의존: MapValidatorSettings, TestLogWriter, ValidationModels(작업·결과), UnityEditor(EditorSceneManager·SessionState)
// 비고: 플레이 모드에 들어갈 때 스크립트가 다시 로드될 수 있어 진행 상태를 Library/MapValidator/queue.json에 둔다.
//       검증기는 설정에 지정한 씬만 연다. Title UI 작업도 지정한 맵 씬으로만 인게임에 들어간다.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pioneer.Validation.EditorTools
{
    // 검증 실행기 (플레이 모드 작업 대기열)
    [InitializeOnLoad]
    public static class MapValidatorRunner
    {
        private const string MasterKey = "audio.masterVolume";
        private const string SfxKey = "audio.sfxVolume";
        private const string BgmKey = "audio.bgmVolume";

        [Serializable]
        private class SceneSetupRecord
        {
            public string Path;
            public bool IsLoaded;
            public bool IsActive;
        }

        [Serializable]
        private class SaveBackup
        {
            public bool HadProgress;
            public string ProgressBackupPath;
            public bool HadMaster;
            public bool HadSfx;
            public bool HadBgm;
            public float Master;
            public float Sfx;
            public float Bgm;
        }

        [Serializable]
        private class QueueState
        {
            public bool Active;
            public bool AbortRequested;
            public int Index;
            public string StartedAt;
            public List<ValidationJob> Jobs = new List<ValidationJob>();
            public List<SceneSetupRecord> OriginalSetup = new List<SceneSetupRecord>();
            public SaveBackup Backup = new SaveBackup();
            public string SettingsSummary;
        }

        public static event Action Changed;

        private static string QueuePath => Path.Combine(ValidationPaths.WorkFolder, "queue.json");
        public static string ReportPath => Path.Combine(ValidationPaths.WorkFolder, "last_report.json");
        private static string ProgressFilePath => Path.Combine(Application.persistentDataPath, "progress.json");

        static MapValidatorRunner()
        {
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        }

        public static bool IsRunning
        {
            get
            {
                QueueState state = LoadQueue();
                return state != null && state.Active;
            }
        }

        // 진행 표시용: (현재 작업 번호, 전체 작업 수, 작업 씬 이름)
        public static bool TryGetProgress(out int index, out int count, out string sceneName)
        {
            QueueState state = LoadQueue();
            index = 0;
            count = 0;
            sceneName = string.Empty;
            if (state == null || !state.Active) return false;
            index = state.Index;
            count = state.Jobs.Count;
            sceneName = state.Index < state.Jobs.Count ? state.Jobs[state.Index].SceneName : string.Empty;
            return true;
        }

        // ── 시작·중지 ────────────────────────────────────────────────────

        public static void StartValidation(MapValidatorSettings settings)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("맵 검증", "플레이 모드나 컴파일이 끝난 뒤 다시 시작하세요.", "확인");
                return;
            }
            if (IsRunning)
            {
                EditorUtility.DisplayDialog("맵 검증", "이미 검증이 진행 중입니다.", "확인");
                return;
            }

            List<string> mapScenes = settings.GetTargetScenePaths();
            string titleScene = settings.RunTitleUseCases ? settings.GetTitleScenePath() : string.Empty;
            if (mapScenes.Count == 0 && string.IsNullOrEmpty(titleScene))
            {
                EditorUtility.DisplayDialog("맵 검증", "검증할 맵 씬을 먼저 지정하세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string missing = FindMissingBuildScenes(mapScenes, titleScene);
            if (!string.IsNullOrEmpty(missing) &&
                !EditorUtility.DisplayDialog("맵 검증", missing + "\n\n그래도 시작할까요? (해당 작업은 오류로 끝날 수 있습니다)", "시작", "취소"))
                return;

            Directory.CreateDirectory(ValidationPaths.WorkFolder);
            var state = new QueueState
            {
                Active = true,
                StartedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                SettingsSummary = (settings.UseSimulator
                                      ? $"시뮬레이터 (런 한도 {settings.SimMaxRuns}회, 물리 재검증 무작위 {settings.RandomCheckCount}개, 시드 {settings.RandomSeed}), "
                                      : "시뮬레이터 끔, ") +
                                  $"물리 탐색 런 한도 {settings.MaxRuns}회, 이동 상한 {settings.MaxCells}칸, 가속 ×{settings.TimeScale:0}, " +
                                  $"결정성 {settings.DeterminismRepeats}회, 두 번째 정답에서 멈춤 {(settings.StopAtSecondSolution ? "예" : "아니오")}, " +
                                  $"인게임 use case {(settings.RunInGameUseCases ? "예" : "아니오")}, UI use case {(string.IsNullOrEmpty(titleScene) ? "아니오" : "예")}",
            };

            foreach (SceneSetup setup in EditorSceneManager.GetSceneManagerSetup())
                state.OriginalSetup.Add(new SceneSetupRecord { Path = setup.path, IsLoaded = setup.isLoaded, IsActive = setup.isActive });

            var mapSceneNames = new List<string>();
            for (int i = 0; i < mapScenes.Count; i++)
            {
                string name = Path.GetFileNameWithoutExtension(mapScenes[i]);
                mapSceneNames.Add(name);
                state.Jobs.Add(new ValidationJob
                {
                    Kind = ValidationJobKind.Map,
                    ScenePath = mapScenes[i],
                    SceneName = name,
                    ResultPath = Path.Combine(ValidationPaths.WorkFolder, $"result_{i:000}.json"),
                    MaxRuns = settings.MaxRuns,
                    MaxCells = settings.MaxCells,
                    TimeScale = settings.TimeScale,
                    DeterminismRepeats = settings.DeterminismRepeats,
                    StopAtSecondSolution = settings.StopAtSecondSolution,
                    RunInGameUseCases = settings.RunInGameUseCases,
                    UseSimulator = settings.UseSimulator,
                    SimMaxRuns = settings.SimMaxRuns,
                    RandomCheckCount = settings.RandomCheckCount,
                    RandomSeed = settings.RandomSeed,
                });
            }
            if (!string.IsNullOrEmpty(titleScene))
            {
                state.Jobs.Add(new ValidationJob
                {
                    Kind = ValidationJobKind.TitleUI,
                    ScenePath = titleScene,
                    SceneName = Path.GetFileNameWithoutExtension(titleScene),
                    ResultPath = Path.Combine(ValidationPaths.WorkFolder, $"result_{state.Jobs.Count:000}.json"),
                    AllowedMapScenes = mapSceneNames,
                });
            }

            foreach (ValidationJob job in state.Jobs)
            {
                if (File.Exists(job.ResultPath)) File.Delete(job.ResultPath);
            }
            BackupSaveData(state.Backup);
            SaveQueue(state);
            Changed?.Invoke();
            EditorApplication.delayCall += RunNext;
        }

        // 지금 작업이 끝나면 멈추도록 표시하고, 플레이 중이면 플레이 모드를 끝낸다
        public static void RequestStop()
        {
            QueueState state = LoadQueue();
            if (state == null || !state.Active) return;
            state.AbortRequested = true;
            SaveQueue(state);
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            else EditorApplication.delayCall += RunNext;
        }

        // 기록된 배치를 그 맵 씬에서 실제 속도로 재생한다 (검증 아님)
        public static void StartReplay(string scenePath, CaseRecord record)
        {
            if (IsRunning || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("맵 검증", "검증이나 플레이 모드가 끝난 뒤 재생하세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var job = new ValidationJob
            {
                Kind = ValidationJobKind.Replay,
                ScenePath = scenePath,
                SceneName = Path.GetFileNameWithoutExtension(scenePath),
                ReplayCase = record,
            };
            SessionState.SetString(ValidationPaths.JobKey, JsonUtility.ToJson(job));
            EditorApplication.isPlaying = true;
        }

        // ── 진행 ─────────────────────────────────────────────────────────

        private static void RunNext()
        {
            QueueState state = LoadQueue();
            if (state == null || !state.Active) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (state.AbortRequested || state.Index >= state.Jobs.Count)
            {
                Finish(state);
                return;
            }

            ValidationJob job = state.Jobs[state.Index];
            if (job.Kind == ValidationJobKind.TitleUI) job.KnownSolutions = CollectKnownSolutions(state);

            if (!File.Exists(job.ScenePath))
            {
                WriteErrorResult(job, $"씬 파일이 없습니다: {job.ScenePath}");
                state.Index++;
                SaveQueue(state);
                EditorApplication.delayCall += RunNext;
                return;
            }

            EditorSceneManager.OpenScene(job.ScenePath, OpenSceneMode.Single);
            SessionState.SetString(ValidationPaths.JobKey, JsonUtility.ToJson(job));
            SessionState.SetString(ValidationPaths.ProgressKey, $"{job.SceneName}: 플레이 모드 시작");
            SaveQueue(state);
            Changed?.Invoke();
            EditorApplication.isPlaying = true;
        }

        private static void HandlePlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            QueueState state = LoadQueue();
            if (state == null || !state.Active) return;
            if (state.Index >= state.Jobs.Count)
            {
                EditorApplication.delayCall += RunNext;
                return;
            }

            ValidationJob job = state.Jobs[state.Index];
            bool neverStarted = !string.IsNullOrEmpty(SessionState.GetString(ValidationPaths.JobKey, string.Empty));
            SessionState.EraseString(ValidationPaths.JobKey);

            if (!File.Exists(job.ResultPath))
            {
                if (neverStarted)
                {
                    WriteErrorResult(job, "검증 세션이 시작되지 않았습니다. 지정 씬이 활성 씬으로 열렸는지, 컴파일 오류가 없는지 확인하세요.");
                }
                else
                {
                    WriteErrorResult(job, "결과 없이 플레이 모드가 끝났습니다 (직접 중지했거나 세션 중 오류).");
                    state.AbortRequested = true;
                }
            }
            else if (job.Kind == ValidationJobKind.TitleUI)
            {
                VerifyQuitSave(job);
            }

            state.Index++;
            SaveQueue(state);
            Changed?.Invoke();
            EditorApplication.delayCall += RunNext;
        }

        // '게임 종료' 직전에 바꾼 설정이 종료 과정에서 저장됐는지 확인한다 (플레이 모드가 끝난 뒤에만 볼 수 있다)
        private static void VerifyQuitSave(ValidationJob job)
        {
            ValidationResult result = ReadResult(job.ResultPath);
            if (result == null || !result.ExpectQuitSave) return;
            float master = PlayerPrefs.GetFloat(MasterKey, -1f);
            bool saved = Mathf.Abs(master - result.ExpectedMasterVolume) < 0.001f;
            result.AddUseCase("타이틀", "게임 종료", "NFR: 종료 직전의 설정이 유실되지 않음(종료 버튼 → 저장 후 종료)", saved,
                $"종료 직전 마스터 볼륨 {result.ExpectedMasterVolume:0.00}, 종료 후 저장값 {master:0.00}");
            File.WriteAllText(job.ResultPath, JsonUtility.ToJson(result));
        }

        // 맵 검증에서 찾은 정답 중 맵마다 첫 번째를 Title UI 작업에 넘긴다 (진행도 저장 검사용)
        private static List<CaseRecord> CollectKnownSolutions(QueueState state)
        {
            var solutions = new List<CaseRecord>();
            foreach (ValidationJob job in state.Jobs)
            {
                if (job.Kind != ValidationJobKind.Map) continue;
                ValidationResult result = ReadResult(job.ResultPath);
                if (result == null || result.Solutions.Count == 0) continue;
                CaseRecord solution = result.Solutions[0];
                solution.SceneName = job.SceneName;
                solutions.Add(solution);
            }
            return solutions;
        }

        private static void Finish(QueueState state)
        {
            var report = new ValidationReport
            {
                StartedAt = state.StartedAt,
                FinishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                SettingsSummary = state.SettingsSummary,
                Aborted = state.AbortRequested,
            };
            foreach (ValidationJob job in state.Jobs)
            {
                ValidationResult result = ReadResult(job.ResultPath);
                if (result == null) continue;
                report.Results.Add(result);
            }
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report));

            string logPath = TestLogWriter.ResolvePath(MapValidatorSettings.instance.LogPath);
            try
            {
                TestLogWriter.Write(logPath, report);
            }
            catch (Exception error)
            {
                Debug.LogError($"[MapValidator] testLog를 쓰지 못했습니다: {error.Message}");
            }

            RestoreSaveData(state.Backup);
            RestoreScenes(state.OriginalSetup);
            state.Active = false;
            SaveQueue(state);
            SessionState.EraseString(ValidationPaths.JobKey);
            SessionState.SetString(ValidationPaths.ProgressKey, state.AbortRequested ? "중지됨" : "완료");
            Changed?.Invoke();

            Debug.Log($"[MapValidator] 검증 {(state.AbortRequested ? "중지" : "완료")}: {report.Results.Count}개 작업, 로그 {logPath}");
        }

        // ── 저장 데이터 백업·복원 ─────────────────────────────────────────

        private static void BackupSaveData(SaveBackup backup)
        {
            backup.HadProgress = File.Exists(ProgressFilePath);
            backup.ProgressBackupPath = Path.Combine(ValidationPaths.WorkFolder, "progress_backup.json");
            if (backup.HadProgress) File.Copy(ProgressFilePath, backup.ProgressBackupPath, true);
            backup.HadMaster = PlayerPrefs.HasKey(MasterKey);
            backup.HadSfx = PlayerPrefs.HasKey(SfxKey);
            backup.HadBgm = PlayerPrefs.HasKey(BgmKey);
            backup.Master = PlayerPrefs.GetFloat(MasterKey, 0f);
            backup.Sfx = PlayerPrefs.GetFloat(SfxKey, 0f);
            backup.Bgm = PlayerPrefs.GetFloat(BgmKey, 0f);
        }

        private static void RestoreSaveData(SaveBackup backup)
        {
            try
            {
                if (backup.HadProgress && File.Exists(backup.ProgressBackupPath)) File.Copy(backup.ProgressBackupPath, ProgressFilePath, true);
                else if (!backup.HadProgress && File.Exists(ProgressFilePath)) File.Delete(ProgressFilePath);
                if (File.Exists(ProgressFilePath + ".tmp")) File.Delete(ProgressFilePath + ".tmp");
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[MapValidator] progress.json을 되돌리지 못했습니다: {error.Message} (백업: {backup.ProgressBackupPath})");
            }
            RestoreFloat(MasterKey, backup.HadMaster, backup.Master);
            RestoreFloat(SfxKey, backup.HadSfx, backup.Sfx);
            RestoreFloat(BgmKey, backup.HadBgm, backup.Bgm);
            PlayerPrefs.Save();
        }

        private static void RestoreFloat(string key, bool had, float value)
        {
            if (had) PlayerPrefs.SetFloat(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        private static void RestoreScenes(List<SceneSetupRecord> records)
        {
            var setups = new List<SceneSetup>();
            foreach (SceneSetupRecord record in records)
            {
                if (string.IsNullOrEmpty(record.Path) || !File.Exists(record.Path)) continue;
                setups.Add(new SceneSetup { path = record.Path, isLoaded = record.IsLoaded, isActive = record.IsActive });
            }
            if (setups.Count == 0) return;
            if (!setups.Exists(s => s.isActive)) setups[0].isActive = true;
            try
            {
                EditorSceneManager.RestoreSceneManagerSetup(setups.ToArray());
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[MapValidator] 원래 열려 있던 씬을 되돌리지 못했습니다: {error.Message}");
            }
        }

        // ── 파일 ─────────────────────────────────────────────────────────

        private static string FindMissingBuildScenes(List<string> mapScenes, string titleScene)
        {
            var enabled = new HashSet<string>();
            var names = new HashSet<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled) continue;
                enabled.Add(scene.path);
                names.Add(Path.GetFileNameWithoutExtension(scene.path));
            }
            var messages = new List<string>();
            if (!names.Contains("Ingame")) messages.Add("Build Settings에 InGame 씬이 없습니다 (맵 씬 단독 Play 시 InGame을 붙이지 못함).");
            if (!string.IsNullOrEmpty(titleScene))
            {
                foreach (string scene in mapScenes)
                {
                    if (!enabled.Contains(scene)) messages.Add($"Build Settings에 없는 맵 씬: {scene} (Title에서 이 맵에 들어갈 수 없음)");
                }
            }
            return string.Join("\n", messages);
        }

        private static void WriteErrorResult(ValidationJob job, string message)
        {
            var result = new ValidationResult
            {
                Kind = job.Kind,
                SceneName = job.SceneName,
                ScenePath = job.ScenePath,
                Verdict = MapVerdict.Error,
                Error = message,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(job.ResultPath) ?? ValidationPaths.WorkFolder);
            File.WriteAllText(job.ResultPath, JsonUtility.ToJson(result));
        }

        public static ValidationResult ReadResult(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                return JsonUtility.FromJson<ValidationResult>(File.ReadAllText(path));
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[MapValidator] 결과를 읽지 못했습니다 ({path}): {error.Message}");
                return null;
            }
        }

        public static ValidationReport LoadReport()
        {
            if (!File.Exists(ReportPath)) return null;
            try
            {
                return JsonUtility.FromJson<ValidationReport>(File.ReadAllText(ReportPath));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static QueueState LoadQueue()
        {
            if (!File.Exists(QueuePath)) return null;
            try
            {
                return JsonUtility.FromJson<QueueState>(File.ReadAllText(QueuePath));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void SaveQueue(QueueState state)
        {
            Directory.CreateDirectory(ValidationPaths.WorkFolder);
            File.WriteAllText(QueuePath, JsonUtility.ToJson(state));
        }
    }

    // 검증 한 번의 전체 결과 (창 표시·testLog 작성용)
    [Serializable]
    public class ValidationReport
    {
        public string StartedAt;
        public string FinishedAt;
        public string SettingsSummary;
        public bool Aborted;
        public List<ValidationResult> Results = new List<ValidationResult>();
    }
}
#endif