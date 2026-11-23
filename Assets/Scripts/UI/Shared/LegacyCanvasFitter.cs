// 역할: 높이 390 기준 Canvas(명세 1.4) 안에서, 옛 1920×1080 기준으로 만든 화면이 예전처럼 보이게 한다.
// 의존: 없음 (부모 RectTransform 크기만 읽는다)
// 비고: 이 오브젝트를 부모 가운데에 두고, 크기를 "부모 크기 ÷ 배율", 배율을 "부모 높이 ÷ 1080"으로 맞춘다.
//       그러면 자식들은 높이 1080짜리 Canvas 안에 있는 것과 같아서, 가장자리에 붙인 앵커도 그대로 동작한다.
//       옛 타이틀·설정·맵 선택 화면을 새 디자인(명세 10장 8번, 단계 8)으로 바꿀 때까지 쓰는 임시 장치다 (사용자 결정 2026-11-14).
//       에디터에서도 맞춰 보이도록 ExecuteAlways다. 값이 바뀔 때만 쓴다.
using UnityEngine;

namespace Pioneer.UI
{
    // 옛 1080 기준 화면 맞춤
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class LegacyCanvasFitter : MonoBehaviour
    {
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        [SerializeField] private float _referenceHeight = 1080f;

        private RectTransform _rect;

        private void OnEnable()
        {
            Fit();
        }

        // 부모 크기가 바뀌었으면 다시 맞춘다 (화면 회전, 해상도 변경)
        private void LateUpdate()
        {
            Fit();
        }

        // 부모 가운데에서 1080 높이로 그린 뒤 부모 높이에 맞게 줄인다
        private void Fit()
        {
            if (_rect == null) _rect = (RectTransform)transform;
            RectTransform parent = _rect.parent as RectTransform;
            if (parent == null || _referenceHeight <= 0f) return;

            Vector2 parentSize = parent.rect.size;
            if (parentSize.y <= 0f) return;

            float scale = parentSize.y / _referenceHeight;
            Vector2 size = parentSize / scale;
            Vector3 localScale = new Vector3(scale, scale, 1f);

            if (_rect.anchorMin != Center) _rect.anchorMin = Center;
            if (_rect.anchorMax != Center) _rect.anchorMax = Center;
            if (_rect.pivot != Center) _rect.pivot = Center;
            if (_rect.anchoredPosition != Vector2.zero) _rect.anchoredPosition = Vector2.zero;
            if ((_rect.sizeDelta - size).sqrMagnitude > 0.0001f) _rect.sizeDelta = size;
            if ((_rect.localScale - localScale).sqrMagnitude > 0.0000001f) _rect.localScale = localScale;
        }
    }
}
