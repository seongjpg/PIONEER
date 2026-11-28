// 역할: 일시정지 창으로, 현재 스테이지 제목("Stage 4-1"), 볼륨 조절(VolumeSettingsView), 나가기·재개 버튼을 표시한다.
// 의존: VolumeSettingsView, CanvasGroup, UITween (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 닫기(X) 버튼과 바깥(어두운 막) 탭은 재개와 같다. 열 때 _openDuration 동안 페이드하면서 카드가 _riseDistance만큼 떠오른다.
//       열고 닫기는 CanvasGroup으로 해서, 닫혀 있어도 오브젝트는 켜진 채 클릭을 막지 않는다. 제목, 닫기, 막, 카드는 비어 있어도 된다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 일시정지 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class PauseView : MonoBehaviour
    {
        [SerializeField] private VolumeSettingsView _volume;
        [SerializeField] private Button _exitButton;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private RectTransform _card;
        [SerializeField] private float _openDuration = 0.2f;
        [SerializeField] private float _riseDistance = 12f;

        private CanvasGroup _canvasGroup;
        private Vector2 _cardHome;
        private Coroutine _openRoutine;

        public event Action ExitClicked;
        public event Action ResumeClicked;

        public VolumeSettingsView Volume => _volume;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_card != null) _cardHome = _card.anchoredPosition;
            _exitButton.onClick.AddListener(() => ExitClicked?.Invoke());
            _resumeButton.onClick.AddListener(() => ResumeClicked?.Invoke());
            if (_closeButton != null) _closeButton.onClick.AddListener(() => ResumeClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => ResumeClicked?.Invoke());
        }

        // 제목 글자를 바꾼다 ("Stage 4-1")
        public void SetTitle(string title)
        {
            if (_title != null) _title.text = title;
        }

        // 창 표시 여부를 바꾼다 (열 때는 페이드와 함께 카드가 떠오르고, 닫으면 바로 숨긴다)
        public void SetVisible(bool visible)
        {
            UITween.Stop(this, ref _openRoutine);
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;

            if (!visible || !isActiveAndEnabled || _openDuration <= 0f)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                if (_card != null) _card.anchoredPosition = _cardHome;
                return;
            }

            _canvasGroup.alpha = 0f;
            _openRoutine = UITween.Play(this, _openDuration, UIEase.EaseOut, t =>
            {
                _canvasGroup.alpha = t;
                if (_card != null) _card.anchoredPosition = _cardHome + new Vector2(0f, -_riseDistance * (1f - t));
            }, () => _openRoutine = null);
        }
    }
}
