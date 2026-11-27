// 역할: 클리어 창. 체크 표시, "Clear!" 제목, 월드 선택으로 나가기·다음 맵(다음 스테이지 번호 표시) 버튼을 표시한다.
// 의존: CanvasGroup, UITween (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 월드의 마지막 맵이면 다음 맵 버튼을 숨기고 나가기 버튼을 가운데로 옮긴다. 바깥(막)을 탭해도 닫히지 않는다.
//       열 때 _openDuration 동안 페이드하면서 카드가 _riseDistance만큼 아래에서 떠오르고, _checkDelay 뒤 체크 표시가 커지며 나타난다.
//       열고 닫기는 CanvasGroup으로 해서 닫혀 있는 동안 클릭을 막지 않는다. 다음 번호 글자, 카드, 체크는 비어 있어도 된다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 클리어 창 View
    [RequireComponent(typeof(CanvasGroup))]
    public class ClearView : MonoBehaviour
    {
        [SerializeField] private Button _nextMapButton;
        [SerializeField] private Button _exitToWorldButton;
        // 다음 맵 버튼 글자 ("Next 4-2")
        [SerializeField] private TMP_Text _nextLabel;
        [SerializeField] private RectTransform _card;
        [SerializeField] private RectTransform _check;
        [SerializeField] private float _openDuration = 0.2f;
        [SerializeField] private float _riseDistance = 12f;
        [SerializeField] private float _checkDelay = 0.1f;
        [SerializeField] private float _checkStartScale = 0.8f;

        private CanvasGroup _canvasGroup;
        private Vector2 _cardHome;
        private Vector2 _exitHome;
        private Coroutine _openRoutine;
        private Coroutine _checkRoutine;

        public event Action NextMapClicked;
        public event Action ExitToWorldClicked;

        // CanvasGroup 캐싱, 원래 위치 기억, 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_card != null) _cardHome = _card.anchoredPosition;
            _exitHome = ((RectTransform)_exitToWorldButton.transform).anchoredPosition;
            _nextMapButton.onClick.AddListener(() => NextMapClicked?.Invoke());
            _exitToWorldButton.onClick.AddListener(() => ExitToWorldClicked?.Invoke());
        }

        // 창을 연다. 다음 맵이 있으면 그 번호를 다음 버튼에 쓰고, 없으면 나가기 버튼만 가운데에 둔다
        public void Show(bool hasNextMap, string nextStage)
        {
            _nextMapButton.gameObject.SetActive(hasNextMap);
            if (hasNextMap && _nextLabel != null) _nextLabel.text = $"Next {nextStage}";
            var exit = (RectTransform)_exitToWorldButton.transform;
            exit.anchoredPosition = hasNextMap ? _exitHome : new Vector2(0f, _exitHome.y);

            SetInteractive(true);
            PlayOpen();
        }

        // 창을 닫는다
        public void Hide()
        {
            UITween.Stop(this, ref _openRoutine);
            UITween.Stop(this, ref _checkRoutine);
            SetInteractive(false);
            _canvasGroup.alpha = 0f;
        }

        // 페이드하며 카드가 떠오르고, 조금 뒤 체크 표시가 커진다
        private void PlayOpen()
        {
            UITween.Stop(this, ref _openRoutine);
            UITween.Stop(this, ref _checkRoutine);
            if (!isActiveAndEnabled || _openDuration <= 0f)
            {
                _canvasGroup.alpha = 1f;
                if (_card != null) _card.anchoredPosition = _cardHome;
                if (_check != null) _check.localScale = Vector3.one;
                return;
            }

            _canvasGroup.alpha = 0f;
            _openRoutine = UITween.Play(this, _openDuration, UIEase.EaseOut, t =>
            {
                _canvasGroup.alpha = t;
                if (_card != null) _card.anchoredPosition = _cardHome + new Vector2(0f, -_riseDistance * (1f - t));
            }, () => _openRoutine = null);

            if (_check == null) return;
            _check.localScale = Vector3.one * _checkStartScale;
            _checkRoutine = UITween.Play(this, _checkDelay, _openDuration, UIEase.EaseOut,
                t => _check.localScale = Vector3.one * Mathf.LerpUnclamped(_checkStartScale, 1f, t),
                () => _checkRoutine = null);
        }

        // 클릭 받기를 켜고 끈다
        private void SetInteractive(bool interactive)
        {
            _canvasGroup.interactable = interactive;
            _canvasGroup.blocksRaycasts = interactive;
        }
    }
}
