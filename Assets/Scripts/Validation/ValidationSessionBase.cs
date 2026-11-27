// 역할: 플레이 모드 검증 세션의 공통 뼈대. 작업 지시를 받아 코루틴을 예외에 안전하게 실행하고,
//       결과를 JSON으로 쓴 뒤 플레이 모드를 끝낸다. 시간 가속(timeScale)과 진행 상황 보고도 맡는다.
// 의존: ValidationModels, UnityEditor(SessionState·EditorApplication)
// 비고: 에디터 전용. 중첩된 IEnumerator를 직접 펼쳐 실행해 어느 단계에서 예외가 나도 결과 파일을 남기고 끝낸다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pioneer.Validation
{
    // 검증 세션 공통 기반
    public abstract class ValidationSessionBase : MonoBehaviour
    {
        protected ValidationJob Job { get; private set; }
        protected ValidationResult Result { get; private set; }
        protected bool ExitPlayModeWhenDone = true;

        private DateTime _startedAt;

        // 세션 오브젝트를 만들고 작업을 넘긴다 (씬을 바꿔도 유지)
        public static T Launch<T>(ValidationJob job) where T : ValidationSessionBase
        {
            var host = new GameObject("[MapValidator] " + typeof(T).Name);
            DontDestroyOnLoad(host);
            T session = host.AddComponent<T>();
            session.Job = job;
            session.Result = new ValidationResult { Kind = job.Kind, SceneName = job.SceneName, ScenePath = job.ScenePath };
            return session;
        }

        private IEnumerator Start()
        {
            _startedAt = DateTime.Now;
            Exception failure = null;
            yield return RunSafely(Body(), error => failure = error);

            TimeAcceleration.End();
            if (failure != null)
            {
                Result.Error = $"{failure.GetType().Name}: {failure.Message}\n{failure.StackTrace}";
                if (string.IsNullOrEmpty(Result.Verdict)) Result.Verdict = MapVerdict.Error;
                Debug.LogException(failure);
            }
            Result.ElapsedSeconds = (DateTime.Now - _startedAt).TotalSeconds;
            WriteResult();
            ReportProgress("완료");

            if (ExitPlayModeWhenDone) EditorApplication.isPlaying = false;
        }

        // 세션 본문
        protected abstract IEnumerator Body();

        // 진행 상황을 에디터 창에 알린다
        protected void ReportProgress(string message)
        {
            SessionState.SetString(ValidationPaths.ProgressKey, message);
        }

        // 결과를 작업이 정한 경로에 쓴다
        protected void WriteResult()
        {
            if (string.IsNullOrEmpty(Job.ResultPath)) return;
            string folder = Path.GetDirectoryName(Job.ResultPath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(Job.ResultPath, JsonUtility.ToJson(Result));
        }

        // 중첩 코루틴을 펼쳐 실행하며, 어느 단계의 예외든 잡아 onError로 넘기고 멈춘다
        protected static IEnumerator RunSafely(IEnumerator root, Action<Exception> onError)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                bool moved;
                try
                {
                    moved = top.MoveNext();
                }
                catch (Exception error)
                {
                    onError(error);
                    yield break;
                }

                if (!moved)
                {
                    stack.Pop();
                    continue;
                }

                object current = top.Current;
                if (current is IEnumerator nested && !(current is CustomYieldInstruction))
                {
                    stack.Push(nested);
                    continue;
                }
                yield return current;
            }
        }
    }

    // 탐색 동안 게임 시간을 빠르게 돌린다. 고정 스텝(fixedDeltaTime)은 바꾸지 않으므로 결과는 실제 속도와 같다
    public static class TimeAcceleration
    {
        private static bool _active;
        private static float _timeScale;
        private static float _maximumDeltaTime;
        private static int _targetFrameRate;
        private static int _vSyncCount;
        private static float _audioVolume;

        public static void Begin(float timeScale)
        {
            if (!_active)
            {
                _timeScale = Time.timeScale;
                _maximumDeltaTime = Time.maximumDeltaTime;
                _targetFrameRate = Application.targetFrameRate;
                _vSyncCount = QualitySettings.vSyncCount;
                _audioVolume = AudioListener.volume;
                _active = true;
            }

            Time.timeScale = Mathf.Clamp(timeScale, 1f, 100f);
            // 한 프레임에 FixedUpdate를 최대 50번까지 돌릴 수 있게 한다
            Time.maximumDeltaTime = Mathf.Max(_maximumDeltaTime, Time.fixedDeltaTime * 50f);
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = 0f;
        }

        public static void End()
        {
            if (!_active) return;
            Time.timeScale = _timeScale;
            Time.maximumDeltaTime = _maximumDeltaTime;
            Application.targetFrameRate = _targetFrameRate;
            QualitySettings.vSyncCount = _vSyncCount;
            AudioListener.volume = _audioVolume;
            _active = false;
        }
    }

    // 플레이 모드가 시작되면 에디터가 남긴 작업을 읽어 세션을 띄운다
    public static class ValidationBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchPendingJob()
        {
            string json = SessionState.GetString(ValidationPaths.JobKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            // 한 번만 쓴다. 이후 사용자가 직접 Play해도 검증이 다시 돌지 않는다
            SessionState.EraseString(ValidationPaths.JobKey);

            ValidationJob job = JsonUtility.FromJson<ValidationJob>(json);
            if (job == null) return;

            // 검증기가 연 지정 씬에서만 동작한다
            string activePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (!string.Equals(activePath, job.ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning($"[MapValidator] 지정 씬({job.ScenePath})이 아닌 씬({activePath})에서 Play되어 검증을 시작하지 않습니다.");
                return;
            }

            switch (job.Kind)
            {
                case ValidationJobKind.Map:
                    ValidationSessionBase.Launch<MapValidationSession>(job);
                    break;
                case ValidationJobKind.TitleUI:
                    ValidationSessionBase.Launch<TitleUIValidationSession>(job);
                    break;
                case ValidationJobKind.Replay:
                    ValidationSessionBase.Launch<ReplaySession>(job);
                    break;
            }
        }
    }
}
#endif