// 역할: UI 애니메이션용 코루틴 보간 도우미. 곡선 3종(ease-in, ease-out, ease-in-out)은 명세 6장의 3차 식이다.
// 의존: 없음 (코루틴을 돌릴 MonoBehaviour만 받는다)
// 비고: 시간은 Time.unscaledDeltaTime을 써서 일시정지(timeScale 0) 중에도 움직인다.
//       apply에는 곡선을 적용한 0~1 값이 들어간다. 시작 값은 호출하는 쪽이 Play 직전에 읽어 두므로,
//       Stop 후 다시 Play하면 현재 값에서 이어서 움직인다.
using System;
using System.Collections;
using UnityEngine;

namespace Pioneer.UI
{
    // 보간 곡선
    public enum UIEase
    {
        EaseIn,
        EaseOut,
        EaseInOut,
    }

    // 코루틴 기반 보간
    public static class UITween
    {
        // duration 동안 곡선을 적용한 0~1 값을 apply에 넘긴다. 끝나면 apply(1) 후 onComplete를 부른다
        public static Coroutine Play(MonoBehaviour host, float duration, UIEase ease, Action<float> apply, Action onComplete = null)
        {
            return host.StartCoroutine(Run(0f, duration, ease, apply, onComplete));
        }

        // delay만큼 기다린 뒤 Play와 같이 보간한다 (기다리는 동안은 apply를 부르지 않는다)
        public static Coroutine Play(MonoBehaviour host, float delay, float duration, UIEase ease, Action<float> apply, Action onComplete = null)
        {
            return host.StartCoroutine(Run(delay, duration, ease, apply, onComplete));
        }

        // 진행 중인 보간을 멈추고 참조를 비운다
        public static void Stop(MonoBehaviour host, ref Coroutine routine)
        {
            if (routine != null && host != null) host.StopCoroutine(routine);
            routine = null;
        }

        // t(0~1)에 곡선을 적용한다 (명세 6장)
        public static float Evaluate(UIEase ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case UIEase.EaseIn:
                    return t * t * t;
                case UIEase.EaseOut:
                {
                    float u = 1f - t;
                    return 1f - u * u * u;
                }
                default:
                {
                    if (t < 0.5f) return 4f * t * t * t;
                    float u = -2f * t + 2f;
                    return 1f - u * u * u / 2f;
                }
            }
        }

        // 보간 코루틴 본체
        private static IEnumerator Run(float delay, float duration, UIEase ease, Action<float> apply, Action onComplete)
        {
            float waited = 0f;
            while (waited < delay)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            if (duration > 0f)
            {
                float elapsed = 0f;
                apply(0f);
                while (elapsed < duration)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                    if (elapsed < duration) apply(Evaluate(ease, elapsed / duration));
                }
            }
            apply(1f);
            onComplete?.Invoke();
        }
    }
}
