// 역할: 타이틀 화면. 가운데 로고와 그 아래 "Touch to Start" 글자를 보이고, 화면 아무 곳이나 탭하면 시작을 알린다.
// 의존: CanvasGroup, Graphic(안내 글자, TextMeshPro 등) (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 버튼이 없다 (설정은 월드 선택의 톱니 버튼, 종료는 뒤로가기 키). 탭은 손을 뗄 때 한 번만 알린다.
//       화면이 보인 직후 _inputDelay 동안은 탭을 받지 않는다 (월드 선택의 뒤로 버튼을 누른 손이 바로 시작으로 이어지지 않게).
//       안내 글자는 투명도 0 ~ _blinkMaxAlpha 사이를 _blinkPeriod 주기로 오간다 (보일 때 가장 진한 상태에서 시작).
//       열고 닫기는 CanvasGroup으로 해서 닫혀 있는 동안 클릭을 막지 않는다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 타이틀 화면 View
    [RequireComponent(typeof(CanvasGroup))]
    public class TitleView : MonoBehaviour
    {
        [SerializeField] private Graphic _prompt;
        [SerializeField] private float _blinkPeriod = 1.5f;
        [SerializeField] private float _blinkMaxAlpha = 0.9f;
        [SerializeField] private float _inputDelay = 0.3f;

        private CanvasGroup _canvasGroup;
        private float _shownTime;
        private bool _accepting;

        public event Action StartClicked;

        // CanvasGroup 캐싱
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        // 안내 글자 깜빡임과 탭 판정
        private void Update()
        {
            if (_canvasGroup.alpha <= 0f) return;

            float elapsed = Time.unscaledTime - _shownTime;
            if (_prompt != null && _blinkPeriod > 0f)
            {
                float wave = 0.5f + 0.5f * Mathf.Cos(elapsed / _blinkPeriod * Mathf.PI * 2f);
                _prompt.canvasRenderer.SetAlpha(_blinkMaxAlpha * wave);
            }

            if (_accepting && elapsed >= _inputDelay && Input.GetMouseButtonUp(0))
            {
                _accepting = false;
                StartClicked?.Invoke();
            }
        }

        // 화면 표시 여부를 바꾼다 (보이면 깜빡임과 탭 대기를 처음부터 시작한다)
        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
            _accepting = visible;
            if (visible) _shownTime = Time.unscaledTime;
        }
    }
}
