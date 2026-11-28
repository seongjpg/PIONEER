// 역할: 설정 창으로, 볼륨 조절(VolumeSettingsView)과 닫기 버튼을 표시한다. 바깥(어두운 막)을 탭해도 닫기를 알린다.
// 의존: VolumeSettingsView, CanvasGroup, UITween (입력을 이벤트로 TitleUIController에 알린다)
// 비고: InGame의 PauseView와 같은 VolumeSettingsView를 쓰며, 열고 닫기는 CanvasGroup으로 한다.
//       열 때 _openDuration 동안 페이드하면서 카드가 _openScale에서 1배로 커진다. 닫기는 바로 숨긴다.
//       닫기 버튼과 바깥 막, 카드는 비어 있어도 된다 (예전 창 호환).
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 설정 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class SettingsView : MonoBehaviour
    {
        [SerializeField] private VolumeSettingsView _volume;
        [SerializeField] private Button _closeButton;
        // 화면 전체를 덮는 어두운 막 (탭하면 닫기)
        [SerializeField] private Button _backdrop;
        // 커지며 나타날 카드
        [SerializeField] private RectTransform _card;
        [SerializeField] private float _openDuration = 0.15f;
        [SerializeField] private float _openScale = 0.95f;

        private CanvasGroup _canvasGroup;
        private Coroutine _openRoutine;

        public event Action CloseClicked;

        public VolumeSettingsView Volume => _volume;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
        }

        // 화면 표시 여부를 바꾼다 (열 때는 페이드와 함께 카드가 살짝 커진다)
        public void SetVisible(bool visible)
        {
            UITween.Stop(this, ref _openRoutine);
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;

            if (!visible || !isActiveAndEnabled || _openDuration <= 0f)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                if (_card != null) _card.localScale = Vector3.one;
                return;
            }

            _canvasGroup.alpha = 0f;
            _openRoutine = UITween.Play(this, _openDuration, UIEase.EaseOut, t =>
            {
                _canvasGroup.alpha = t;
                if (_card != null) _card.localScale = Vector3.one * Mathf.LerpUnclamped(_openScale, 1f, t);
            }, () => _openRoutine = null);
        }
    }
}
