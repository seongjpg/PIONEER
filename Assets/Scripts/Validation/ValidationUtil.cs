// 역할: 검증 세션이 공용으로 쓰는 도구 모음. 비공개 직렬화 필드 읽기, 버튼 누르기, 이벤트 발생, 대기를 맡는다.
// 의존: UnityEngine.UI(Button), EventSystems, System.Reflection
// 비고: 에디터 전용. 게임 코드를 고치지 않고 View의 버튼과 입력 라우터의 이벤트를 실제 사용자 입력처럼 흉내 내기 위해 리플렉션을 쓴다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pioneer.Validation
{
    public static class ValidationUtil
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // 비공개 필드를 읽는다 (상위 클래스까지 찾는다). 없으면 default
        public static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = FindField(target, fieldName);
            if (field == null) return default;
            object value = field.GetValue(target);
            return value is T typed ? typed : default;
        }

        // 필드가 실제로 있는지 반환한다 (게임 코드의 필드 이름이 바뀌었는지 확인용)
        public static bool HasField(object target, string fieldName)
        {
            return FindField(target, fieldName) != null;
        }

        private static FieldInfo FindField(object target, string fieldName)
        {
            if (target == null) return null;
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(fieldName, InstanceFlags | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        // 필드형 이벤트(event Action ...)를 바깥에서 발생시킨다. 구독자가 없으면 false
        public static bool RaiseEvent(object target, string eventName, params object[] args)
        {
            Delegate handler = GetField<Delegate>(target, eventName);
            if (handler == null) return false;
            handler.DynamicInvoke(args);
            return true;
        }

        // 버튼을 실제 클릭처럼 누른다. 꺼져 있거나(활성 아님) 조작 불가(interactable·CanvasGroup)면 누르지 못하고 false
        public static bool Click(Button button)
        {
            if (!CanClick(button)) return false;
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
            return true;
        }

        // 버튼이 지금 눌릴 수 있는 상태인지 반환한다
        public static bool CanClick(Button button)
        {
            return button != null && button.IsActive() && button.IsInteractable();
        }

        // CanvasGroup 기반 View가 보이고 입력을 받는지 반환한다
        public static bool IsVisible(Component view)
        {
            if (view == null) return false;
            CanvasGroup group = view.GetComponent<CanvasGroup>();
            if (group == null) return view.gameObject.activeInHierarchy;
            return view.gameObject.activeInHierarchy && group.alpha > 0.99f && group.interactable && group.blocksRaycasts;
        }

        // CanvasGroup 기반 View가 완전히 숨었는지 반환한다
        public static bool IsHidden(Component view)
        {
            if (view == null) return true;
            CanvasGroup group = view.GetComponent<CanvasGroup>();
            if (group == null) return !view.gameObject.activeInHierarchy;
            return !view.gameObject.activeInHierarchy || (group.alpha < 0.01f && !group.blocksRaycasts);
        }

        // 조건이 참이 될 때까지 실제 시간 기준으로 기다린다. 결과는 done으로 받는다
        public static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, Action<bool> done)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                bool ok;
                try { ok = condition(); }
                catch (Exception) { ok = false; }
                if (ok)
                {
                    done?.Invoke(true);
                    yield break;
                }
                if (Time.realtimeSinceStartup - start > timeoutSeconds)
                {
                    done?.Invoke(false);
                    yield break;
                }
                yield return null;
            }
        }

        // FixedUpdate 스텝을 지정한 수만큼 기다린다
        public static IEnumerator WaitFixedSteps(int steps)
        {
            var wait = new WaitForFixedUpdate();
            for (int i = 0; i < steps; i++) yield return wait;
        }

        // 실제 시간으로 기다린다 (timeScale 영향 없음)
        public static IEnumerator WaitRealtime(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        // 월드 좌표를 화면 좌표로 바꾼다 (카메라가 없으면 false)
        public static bool WorldToScreen(Camera camera, Vector3 world, out Vector2 screen)
        {
            screen = default;
            if (camera == null) return false;
            Vector3 point = camera.WorldToScreenPoint(world);
            screen = point;
            return point.z > 0f && camera.pixelRect.Contains(screen);
        }

        // 셀 좌표 표기
        public static string CellText(Vector3Int cell)
        {
            return $"({cell.x},{cell.y})";
        }
    }
}
#endif