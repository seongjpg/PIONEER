// 역할: 월드 선택 화면 v3 (명세 4장). 카드 한 장을 화면 좌우 탭이나 가로 스와이프로 넘기고(끝에서 반대쪽으로), 열린 카드를 탭하면 공을 내보낸 뒤 알린다.
// 의존: WorldCardView, UITween, CanvasGroup, EventSystem (입력을 이벤트로 TitleUIController에 알린다)
// 입력: 화면 폭의 왼쪽 1/3 탭 = 이전, 오른쪽 1/3 탭 = 다음, 왼쪽으로 스와이프 = 다음, 오른쪽 = 이전 (사용자 결정 2026-11-14, 화살표 대신).
//       탭과 스와이프는 이 화면의 배경 Image가 받은 이벤트가 이 컴포넌트까지 올라와서 처리된다. 화살표 버튼 칸은 비워도 된다.
//       좌우 꺾쇠 화살표(요청 2026-11-30): 넘길 수 있다는 표시로 바깥쪽으로 들썩이고, 넘긴 쪽은 잠깐 커진다. 월드가 하나면 숨긴다.
// 비고: 카드 수와 내용(번호, 열림)은 Controller가 BuildCards·SetCard로 준다. 카드 오브젝트는 두 장만 만들어 번갈아 쓴다.
//       넘김: 0.3초 ease-out, 나가는 카드는 화면 폭만큼 밀려 나가고 들어오는 카드는 반대쪽 화면 밖에서 들어온다(명세 4.4).
//       넘기는 도중 다시 누르면 진행 중인 넘김을 끝 상태로 보낸 뒤 다음 넘김을 시작한다.
//       열린 카드 탭: 입력을 막고 공이 x = (Canvas 폭 / 2) + 48까지 0.4초 ease-in으로 나간 뒤 WorldSelected를 보낸다(명세 4.5).
//       잠긴 카드는 버튼이 꺼져 있어 반응이 없다. 화면을 숨기면 공을 가운데로 되돌린다.
//       테마(명세 7장): 배경은 bg, 카드 뒤 빛은 main 22%이고, 넘길 때 같은 0.3초 동안 다음 월드 색으로 바뀐다. 테마는 월드 번호로 찾는다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 선택 View
    [RequireComponent(typeof(CanvasGroup))]
    public class WorldSelectView : MonoBehaviour, IPointerClickHandler, IDragHandler, IEndDragHandler
    {
        // 카드 한 장의 표시 내용
        private struct CardData
        {
            public int Number;
            public bool Unlocked;
        }

        [SerializeField] private Button _backButton;
        // 오른쪽 위 톱니 버튼 (설정 창 열기). 비어 있어도 된다
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private RectTransform _cardRoot;
        [SerializeField] private WorldCardView _cardPrefab;
        [SerializeField] private RectTransform _ball;

        [Header("테마 (명세 7장)")]
        [SerializeField] private WorldThemeSet _themeSet;
        [SerializeField] private Graphic _background;
        [SerializeField] private Graphic _glow;
        [SerializeField, Range(0f, 1f)] private float _glowAlpha = 0.22f;

        [Header("시간 (명세 4.4, 4.5)")]
        [SerializeField] private float _slideDuration = 0.3f;
        [SerializeField] private float _ballExitDuration = 0.4f;
        [SerializeField] private float _ballExitMargin = 48f;

        [Header("넘기기 입력")]
        [SerializeField, Range(0.1f, 0.5f), Tooltip("화면 폭에서 왼쪽·오른쪽 탭 영역이 차지하는 비율")] private float _sideTapRatio = 1f / 3f;
        [SerializeField, Tooltip("넘기기로 인정할 가로 스와이프 거리 (Canvas 단위)")] private float _swipeDistance = 60f;

        [Header("좌우 넘김 화살표 연출 (지오메트리 대시 참고)")]
        [SerializeField, Tooltip("화살표가 바깥쪽으로 들썩이는 거리 (Canvas 단위)")] private float _arrowNudge = 5f;
        [SerializeField, Tooltip("들썩임 한 번의 주기 (초)")] private float _arrowNudgePeriod = 1.1f;
        [SerializeField, Tooltip("넘길 때 그쪽 화살표가 커지는 배율")] private float _arrowPunchScale = 1.25f;
        [SerializeField] private float _arrowPunchDuration = 0.18f;

        private readonly List<CardData> _data = new List<CardData>();
        private CanvasGroup _canvasGroup;
        private Canvas _rootCanvas;
        private RectTransform _canvasRect;
        private WorldCardView _currentCard;
        private WorldCardView _spareCard;
        private Vector2 _ballHome;
        private int _currentWorld;
        private bool _isLeaving;
        private Coroutine _slideRoutine;
        private Coroutine _ballRoutine;
        // 화살표 버튼 안의 그림(Icon 자식, 없으면 버튼 자신)과 그 원래 위치, 커짐 연출 시작 시각
        private RectTransform _prevIcon;
        private RectTransform _nextIcon;
        private Vector2 _prevIconHome;
        private Vector2 _nextIconHome;
        private float _prevPunchTime = -10f;
        private float _nextPunchTime = -10f;

        public event Action<int> WorldSelected;
        public event Action BackClicked;
        public event Action SettingsClicked;

        public int CurrentWorld => _currentWorld;

        // 참조 캐싱, 카드 두 장 준비, 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                _rootCanvas = canvas.rootCanvas;
                _canvasRect = (RectTransform)_rootCanvas.transform;
            }
            if (_ball != null) _ballHome = _ball.anchoredPosition;

            _currentCard = CreateCard();
            _spareCard = CreateCard();
            if (_spareCard != null) _spareCard.gameObject.SetActive(false);

            _backButton.onClick.AddListener(() => BackClicked?.Invoke());
            // 화살표는 없어도 된다 (화면 좌우 탭과 스와이프로 넘긴다)
            if (_settingsButton != null) _settingsButton.onClick.AddListener(() => SettingsClicked?.Invoke());
            _prevIcon = FindArrowIcon(_prevButton, out _prevIconHome);
            _nextIcon = FindArrowIcon(_nextButton, out _nextIconHome);
            if (_prevButton != null) _prevButton.onClick.AddListener(() => Slide(-1));
            if (_nextButton != null) _nextButton.onClick.AddListener(() => Slide(1));
        }

        // 화살표 버튼 안의 "Icon" 자식을 찾는다 (없으면 버튼 자신을 움직인다)
        private static RectTransform FindArrowIcon(Button button, out Vector2 home)
        {
            home = default;
            if (button == null) return null;
            Transform icon = button.transform.Find("Icon");
            var rect = (RectTransform)(icon != null ? icon : button.transform);
            home = rect.anchoredPosition;
            return rect;
        }

        // 좌우 화살표 연출: 넘길 수 있다는 표시로 바깥쪽으로 천천히 들썩이고, 넘긴 쪽은 잠깐 커졌다 돌아온다
        private void Update()
        {
            if (_canvasGroup.alpha <= 0f) return;
            bool canSlide = _data.Count > 1;
            float wave = _arrowNudgePeriod > 0f ? 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime / _arrowNudgePeriod * Mathf.PI * 2f) : 0f;
            AnimateArrow(_prevButton, _prevIcon, _prevIconHome, -1f, wave, _prevPunchTime, canSlide);
            AnimateArrow(_nextButton, _nextIcon, _nextIconHome, 1f, wave, _nextPunchTime, canSlide);
        }

        // 화살표 하나의 위치(바깥쪽 들썩임)와 크기(넘길 때 커짐)를 정한다. 넘길 월드가 하나뿐이면 숨긴다
        private void AnimateArrow(Button button, RectTransform icon, Vector2 home, float side, float wave, float punchTime, bool visible)
        {
            if (button == null || icon == null) return;
            if (button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
            if (!visible) return;

            icon.anchoredPosition = home + new Vector2(side * _arrowNudge * wave, 0f);
            float t = _arrowPunchDuration > 0f ? (Time.unscaledTime - punchTime) / _arrowPunchDuration : 1f;
            float punch = t < 1f ? Mathf.Lerp(_arrowPunchScale, 1f, UITween.Evaluate(UIEase.EaseOut, t)) : 1f;
            icon.localScale = new Vector3(punch, punch, 1f);
        }

        // 화면 왼쪽·오른쪽 영역 탭: 이전·다음 월드 (가운데는 카드 버튼이 먼저 받는다)
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging || Screen.width <= 0) return;

            float x = eventData.position.x / Screen.width;
            if (x < _sideTapRatio) Slide(-1);
            else if (x > 1f - _sideTapRatio) Slide(1);
        }

        // 끌기를 받기 위해 필요하다 (위치는 놓을 때 계산한다)
        public void OnDrag(PointerEventData eventData)
        {
        }

        // 스와이프: 가로로 충분히 끌었으면 왼쪽으로 민 경우 다음, 오른쪽이면 이전 월드
        public void OnEndDrag(PointerEventData eventData)
        {
            Vector2 delta = eventData.position - eventData.pressPosition;
            float scale = _rootCanvas != null && _rootCanvas.scaleFactor > 0f ? _rootCanvas.scaleFactor : 1f;
            float dx = delta.x / scale;
            if (Mathf.Abs(dx) < _swipeDistance || Mathf.Abs(delta.x) <= Mathf.Abs(delta.y)) return;

            Slide(dx < 0f ? 1 : -1);
        }

        // 월드 수만큼 카드 내용 칸을 준비한다
        public void BuildCards(int worldCount)
        {
            while (_data.Count < worldCount) _data.Add(new CardData());
            if (_data.Count > worldCount) _data.RemoveRange(worldCount, _data.Count - worldCount);
            if (_currentWorld >= worldCount) _currentWorld = 0;
        }

        // 카드 하나의 월드 번호(카드 글자, 테마)와 열림 여부를 정한다. 지금 보이는 카드면 바로 다시 그린다
        public void SetCard(int worldIndex, int worldNumber, bool unlocked)
        {
            if (worldIndex < 0 || worldIndex >= _data.Count) return;
            _data[worldIndex] = new CardData { Number = worldNumber, Unlocked = unlocked };
            if (worldIndex == _currentWorld && _currentCard != null)
            {
                Fill(_currentCard, worldIndex);
                ApplyTheme(worldIndex);
            }
        }

        // 애니메이션 없이 해당 월드 카드를 가운데에 보여 준다
        public void ShowWorld(int worldIndex)
        {
            if (_data.Count == 0 || _currentCard == null) return;
            FinishSlide();
            _currentWorld = Wrap(worldIndex);
            Fill(_currentCard, _currentWorld);
            _currentCard.gameObject.SetActive(true);
            _currentCard.RectTransform.anchoredPosition = Vector2.zero;
            if (_spareCard != null) _spareCard.gameObject.SetActive(false);
            ApplyTheme(_currentWorld);
        }

        // 화면 표시 여부를 바꾼다 (닫으면 보이지 않고 클릭도 받지 않으며, 공을 가운데로 되돌린다)
        public void SetVisible(bool visible)
        {
            if (!visible)
            {
                FinishSlide();
                UITween.Stop(this, ref _ballRoutine);
                _isLeaving = false;
                if (_ball != null) _ball.anchoredPosition = _ballHome;
            }

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }

        // 꺼질 때 진행 중인 애니메이션을 끝 상태로 보낸다
        private void OnDisable()
        {
            FinishSlide();
            UITween.Stop(this, ref _ballRoutine);
            _isLeaving = false;
            if (_ball != null) _ball.anchoredPosition = _ballHome;
        }

        // direction(+1 다음, −1 이전)으로 카드를 넘긴다. 끝에서는 반대쪽으로 돌아간다
        private void Slide(int direction)
        {
            if (_isLeaving || _data.Count <= 1 || _currentCard == null || _spareCard == null) return;
            FinishSlide();
            if (direction < 0) _prevPunchTime = Time.unscaledTime;
            else _nextPunchTime = Time.unscaledTime;

            int nextWorld = Wrap(_currentWorld + direction);
            WorldCardView outgoing = _currentCard;
            WorldCardView incoming = _spareCard;
            Fill(incoming, nextWorld);
            incoming.gameObject.SetActive(true);

            // 다음(▶)이면 현재 카드가 왼쪽으로 나가고 새 카드가 오른쪽에서 들어온다
            float width = CanvasWidth();
            float outEnd = -direction * width;
            float inStart = direction * width;
            outgoing.RectTransform.anchoredPosition = Vector2.zero;
            incoming.RectTransform.anchoredPosition = new Vector2(inStart, 0f);

            _currentCard = incoming;
            _spareCard = outgoing;
            _currentWorld = nextWorld;

            // 배경색과 빛 색도 같은 시간 동안 다음 월드 색으로 (명세 7장)
            Color backgroundFrom = _background != null ? _background.color : Color.white;
            Color glowFrom = _glow != null ? _glow.color : Color.clear;
            bool themed = TryGetThemeColors(nextWorld, out Color backgroundTo, out Color glowTo);

            _slideRoutine = UITween.Play(this, _slideDuration, UIEase.EaseOut, t =>
            {
                outgoing.RectTransform.anchoredPosition = new Vector2(Mathf.Round(Mathf.LerpUnclamped(0f, outEnd, t)), 0f);
                incoming.RectTransform.anchoredPosition = new Vector2(Mathf.Round(Mathf.LerpUnclamped(inStart, 0f, t)), 0f);
                if (!themed) return;
                if (_background != null) _background.color = Color.Lerp(backgroundFrom, backgroundTo, t);
                if (_glow != null) _glow.color = Color.Lerp(glowFrom, glowTo, t);
            }, () =>
            {
                _slideRoutine = null;
                outgoing.gameObject.SetActive(false);
            });
        }

        // 진행 중인 넘김을 끝 상태(새 카드 가운데, 나간 카드 숨김, 새 월드 색)로 보낸다
        private void FinishSlide()
        {
            if (_slideRoutine == null) return;
            UITween.Stop(this, ref _slideRoutine);
            if (_currentCard != null) _currentCard.RectTransform.anchoredPosition = Vector2.zero;
            if (_spareCard != null) _spareCard.gameObject.SetActive(false);
            ApplyTheme(_currentWorld);
        }

        // 해당 월드의 배경색과 빛 색을 바로 적용한다 (테마 세트가 없으면 그대로 둔다)
        private void ApplyTheme(int worldIndex)
        {
            if (!TryGetThemeColors(worldIndex, out Color background, out Color glow)) return;
            if (_background != null) _background.color = background;
            if (_glow != null) _glow.color = glow;
        }

        // 해당 월드의 배경색(bg)과 빛 색(main, 22%)
        private bool TryGetThemeColors(int worldIndex, out Color background, out Color glow)
        {
            background = default;
            glow = default;
            if (!TryGetTheme(worldIndex, out WorldTheme theme)) return false;
            background = theme.Background;
            glow = theme.Main;
            glow.a = _glowAlpha;
            return true;
        }

        private bool TryGetTheme(int worldIndex, out WorldTheme theme)
        {
            theme = default;
            return _themeSet != null && worldIndex >= 0 && worldIndex < _data.Count && _themeSet.TryGet(_data[worldIndex].Number, out theme);
        }

        // 카드 탭: 지금 가운데 카드가 열려 있으면 입력을 막고 공을 내보낸 뒤 알린다
        private void HandleCardClicked(int worldIndex)
        {
            if (_isLeaving || worldIndex != _currentWorld || worldIndex < 0 || worldIndex >= _data.Count || !_data[worldIndex].Unlocked) return;
            FinishSlide();
            _isLeaving = true;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            if (_ball == null)
            {
                WorldSelected?.Invoke(worldIndex);
                return;
            }

            Vector2 start = _ballHome;
            float endX = CanvasWidth() * 0.5f + _ballExitMargin;
            _ballRoutine = UITween.Play(this, _ballExitDuration, UIEase.EaseIn, t =>
            {
                _ball.anchoredPosition = new Vector2(Mathf.LerpUnclamped(start.x, endX, t), start.y);
            }, () =>
            {
                _ballRoutine = null;
                WorldSelected?.Invoke(worldIndex);
            });
        }

        // 카드 오브젝트 하나를 만든다
        private WorldCardView CreateCard()
        {
            if (_cardPrefab == null || _cardRoot == null)
            {
                Debug.LogError("[WorldSelectView] Card Prefab(WorldCardView)과 Card Root를 연결해야 합니다.");
                return null;
            }

            WorldCardView card = Instantiate(_cardPrefab, _cardRoot);
            RectTransform rect = card.RectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            card.Clicked += HandleCardClicked;
            return card;
        }

        private void Fill(WorldCardView card, int worldIndex)
        {
            CardData data = _data[worldIndex];
            WorldTheme? theme = TryGetTheme(worldIndex, out WorldTheme found) ? found : (WorldTheme?)null;
            card.SetCard(worldIndex, data.Number.ToString(), data.Unlocked, theme);
        }

        private int Wrap(int worldIndex)
        {
            int count = _data.Count;
            return count == 0 ? 0 : ((worldIndex % count) + count) % count;
        }

        // Canvas 폭 (Canvas 단위). 기기 비율에 따라 844보다 넓어질 수 있다 (명세 1.4)
        private float CanvasWidth()
        {
            return _canvasRect != null ? _canvasRect.rect.width : 844f;
        }
    }
}
