// 역할: 화면 전환 효과. 화면 가운데로 검은 원이 좁혀져 다 덮은 뒤(이때 화면을 바꾼다), 다시 원이 넓어지며 새 화면이 드러난다.
// 의존: Graphic(Image, 색 검정, Source Image 없음), Pioneer/UI/IrisWipe 셰이더를 쓴 재질, UITween
// 비고: 이 오브젝트는 Canvas의 마지막 자식으로 두고 화면 전체로 늘린다. 재생하지 않을 때는 그리지 않고 터치도 막지 않는다.
//       재생 중에는 터치를 막는다. 재질은 실행 중 복사본을 만들어 쓰므로 원본 재질 에셋은 바뀌지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 원형 화면 전환 View
    [RequireComponent(typeof(Graphic))]
    public class IrisTransitionView : MonoBehaviour
    {
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");

        [SerializeField] private float _closeDuration = 0.45f;
        [SerializeField] private float _holdDuration = 0.15f;
        [SerializeField] private float _openDuration = 0.45f;
        // 원 가장자리 흐림 (화면 높이 기준 비율)
        [SerializeField] private float _softness = 0.004f;

        private Graphic _graphic;
        private Material _material;
        private RectTransform _rect;
        private Coroutine _routine;

        // 재생 중인지 (재생 중에는 다시 재생하지 않는다)
        public bool IsPlaying => _routine != null;

        // 재질 복사본을 만들고 처음에는 숨긴다
        private void Awake()
        {
            _graphic = GetComponent<Graphic>();
            _rect = (RectTransform)transform;
            Material source = _graphic.material;
            if (source == null || !source.HasProperty(RadiusId))
            {
                Debug.LogError("[IrisTransitionView] Image의 Material에 IrisWipe 재질(Pioneer/UI/IrisWipe 셰이더)을 넣어야 합니다.");
            }
            else
            {
                _material = new Material(source);
                _graphic.material = _material;
            }
            _graphic.enabled = false;
        }

        // 복사한 재질을 지운다
        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        // 꺼질 때 재생을 멈추고 숨긴다
        private void OnDisable()
        {
            UITween.Stop(this, ref _routine);
            if (_graphic != null) _graphic.enabled = false;
        }

        // 원을 좁혀 덮고 → onCovered(화면 바꾸기) → 잠시 뒤 원을 넓힌다. 재생 중이거나 재질이 없으면 false (호출한 쪽이 바로 바꾼다)
        public bool Play(Action onCovered, Action onFinished = null)
        {
            if (IsPlaying || _material == null || !isActiveAndEnabled) return false;

            _graphic.enabled = true;
            _graphic.raycastTarget = true;
            _material.SetFloat(SoftnessId, _softness);
            SetRadius(MaxRadius());

            _routine = UITween.Play(this, _closeDuration, UIEase.EaseIn, t => SetRadius(Mathf.Lerp(MaxRadius(), 0f, t)), () =>
            {
                // 다 덮었다: 가운데 점까지 남지 않게 완전히 덮고 화면을 바꾼다
                SetRadius(-1f);
                onCovered?.Invoke();
                _routine = UITween.Play(this, _holdDuration, _openDuration, UIEase.EaseOut, t => SetRadius(Mathf.Lerp(0f, MaxRadius(), t)), () =>
                {
                    _routine = null;
                    _graphic.enabled = false;
                    onFinished?.Invoke();
                });
            });
            return true;
        }

        // 원 반지름과 화면 비를 재질에 넣는다
        private void SetRadius(float radius)
        {
            Rect rect = _rect.rect;
            _material.SetFloat(AspectId, rect.height > 0f ? rect.width / rect.height : 1f);
            _material.SetFloat(RadiusId, radius);
        }

        // 화면 모서리까지 다 드러나는 반지름 (가운데에서 모서리까지의 거리 + 흐림)
        private float MaxRadius()
        {
            Rect rect = _rect.rect;
            float aspect = rect.height > 0f ? rect.width / rect.height : 1f;
            return 0.5f * Mathf.Sqrt(aspect * aspect + 1f) + _softness;
        }
    }
}
