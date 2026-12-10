// 역할: 배치 가능한 오브젝트 슬롯을 화면 오른쪽 세로 서랍으로 표시한다. 남은 수량·선택 상태를 보여 주고, 손잡이로 열고 닫는다.
// 의존: ObjectSlotView, UITween, EventSystem, PlacementSlot·PlaceableTile(Objects) (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 서랍 개편 (사용자 결정 2026-11-30). 1열, 위에서 아래로 쌓고 넘치면 스크롤한다. 닫힌 채로 시작한다.
//       열고 닫기: 손잡이(_toggleButton) 탭, 또는 손잡이·서랍 빈 곳을 옆으로 끌기 (놓으면 가까운 쪽으로 붙는다).
//       손잡이는 서랍 맨 아래 칸 자리에 고정되어 움직이지 않고 꺾쇠 방향만 바뀐다(_fixedHandle). 그 칸은 슬롯이 쓰지 않는다.
//       스크롤: 마우스 휠, 또는 서랍 빈 곳을 위아래로 끌기. 끌기 방향은 처음 움직인 쪽(가로/세로)으로 정한다.
//       슬롯 위에서 시작한 끌기는 이 View가 아니라 InGameInputRouter가 목록 드래그(배치)로 처리한다 (TryGetTileAt으로 판정).
//       서랍은 맵을 덮는다(카메라를 비키지 않음). 수량 0인 슬롯도 남긴다. 슬롯은 _slotRoot(스크롤 내용) 아래에 만든다.
//       서랍 배경이 터치를 받으므로 서랍 위 입력은 맵으로 가지 않는다. 남은 개수 합계 배지는 없다(SetTotal은 호환용).
using System;
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 오브젝트 서랍 View
    public class ObjectListView : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        // 끌기가 무엇으로 정해졌는지
        private enum DragMode { None, Slide, Scroll }

        // 슬롯 앵커·피벗: 위 가운데 (위에서 아래로 쌓는다)
        private static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);

        [Header("서랍")]
        [SerializeField, Tooltip("옆으로 움직이는 서랍 판 (비우면 이 오브젝트). 오른쪽 끝에 붙고, 닫히면 자기 폭만큼 오른쪽으로 나간다")]
        private RectTransform _panel;
        [SerializeField, Tooltip("손잡이 버튼. 탭하면 열고 닫는다")] private Button _toggleButton;
        [SerializeField, Tooltip("손잡이의 꺾쇠. 닫혔을 때 왼쪽(열 방향), 열렸을 때 오른쪽을 가리키게 돌린다")] private RectTransform _caret;
        [SerializeField, Tooltip("꺾쇠 그림이 원래 가리키는 방향 (도, 0 = 오른쪽)")] private float _caretSpriteAngle;
        [SerializeField, Tooltip("서랍이 닫혔을 때 꺾쇠 색 (어두운 맵 위)")] private Color _caretClosedColor = Color.white;
        [SerializeField, Tooltip("서랍이 열렸을 때 꺾쇠 색 (밝은 서랍 배경 위, 타이틀 남색)")] private Color _caretOpenColor = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField, Tooltip("체크하면 손잡이가 서랍을 따라 움직이지 않고 화면 제자리에 있다 (방향만 바뀐다). 손잡이는 서랍 판의 자식이어야 한다")]
        private bool _fixedHandle = true;

        [Header("슬롯 목록")]
        [SerializeField, Tooltip("스크롤 영역 (RectMask2D). 이 안에서만 슬롯이 보인다")] private RectTransform _viewport;
        [SerializeField, Tooltip("슬롯을 넣을 스크롤 내용. 위쪽 가운데 기준")] private RectTransform _slotRoot;
        [SerializeField] private ObjectSlotView _slotPrefab;
        [SerializeField] private Camera _uiCamera;
        [SerializeField] private float _slotSpacing = 68f;
        [SerializeField, Tooltip("목록 위아래 여백")] private float _padding = 10f;
        [SerializeField, Tooltip("휠 한 칸에 움직이는 거리")] private float _wheelStep = 40f;

        [Header("시안 비교 (플레이 중에 바꿔도 바로 반영)")]
        [SerializeField, Tooltip("서랍 판 배경 이미지 (비우면 서랍 판의 Image)")] private Image _panelBackground;
        [SerializeField, Tooltip("체크하면 서랍에 배경, 끄면 완전 투명 (터치는 어느 쪽이든 받는다)")] private bool _translucentBackground = true;
        [SerializeField] private Color _translucentColor = new Color(0.957f, 0.973f, 0.984f, 0.6f);
        [SerializeField, Tooltip("체크하면 오브젝트 칸의 배경·테두리를 보인다")] private bool _showSlotFrame = true;

        [Header("시간과 처음 상태")]
        [SerializeField] private float _duration = 0.25f;
        [SerializeField, Tooltip("체크하면 맵이 시작될 때 서랍이 열려 있습니다.")] private bool _startExpanded;

        private readonly List<ObjectSlotView> _slotViews = new List<ObjectSlotView>();
        private readonly List<PlaceableTile> _tiles = new List<PlaceableTile>();

        private bool _isExpanded;
        // 0 = 닫힘, 1 = 열림. 애니메이션과 끌기 모두 이 값을 바꾼다
        private float _progress;
        private Coroutine _drawerRoutine;
        private float _scroll;
        private DragMode _dragMode;
        private float _dragStartProgress;
        private Canvas _rootCanvas;
        // 손잡이의 열린 상태 위치 (닫히면 서랍이 밀려난 만큼 반대로 옮겨 화면 제자리에 둔다)
        private RectTransform _handleRect;
        private Vector2 _handleHome;
        private Graphic _caretGraphic;
        // 마지막으로 적용한 시안 값 (바뀌었는지 비교용)
        private bool _styleDirty = true;
        private bool _appliedTranslucent;
        private bool _appliedSlotFrame;
        private Color _appliedColor;

        public event Action<PlaceableTile> ObjectSelected;
        // 서랍을 열거나 닫음 (true = 열림)
        public event Action<bool> ExpandedChanged;

        public bool IsExpanded => _isExpanded;
        private RectTransform Panel => _panel != null ? _panel : (RectTransform)transform;

        // 손잡이 연결과 처음 상태(기본: 닫힘)를 애니메이션 없이 적용한다
        private void Awake()
        {
            if (_toggleButton != null)
            {
                _toggleButton.onClick.AddListener(HandleToggleClicked);
                _handleRect = (RectTransform)_toggleButton.transform;
                _handleHome = _handleRect.anchoredPosition;
            }
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null) _rootCanvas = canvas.rootCanvas;
            _isExpanded = _startExpanded;
            _progress = _startExpanded ? 1f : 0f;
            ApplyRaycastBlocking();
            ApplyProgress();
            ApplyStyle();
        }

        // Inspector에서 시안 값을 바꾸면 다음 프레임에 반영한다
        // (OnValidate 안에서 UI 색을 바꾸면 Unity가 다시 그리지 않는 경우가 있어, 여기서는 표시만 하고 Update에서 적용한다)
        private void OnValidate()
        {
            _styleDirty = true;
        }

        // 시안 값이 바뀌었으면 적용한다 (플레이 중 Inspector 변경 반영)
        private void Update()
        {
            if (!_styleDirty && _appliedTranslucent == _translucentBackground && _appliedSlotFrame == _showSlotFrame
                && _appliedColor == _translucentColor) return;
            ApplyStyle();
        }

        // 서랍 배경(투명/반투명)과 칸 배경(보임/숨김)을 적용한다
        private void ApplyStyle()
        {
            _styleDirty = false;
            _appliedTranslucent = _translucentBackground;
            _appliedSlotFrame = _showSlotFrame;
            _appliedColor = _translucentColor;
            Image background = _panelBackground != null ? _panelBackground : GetComponent<Image>();
            if (background != null)
            {
                background.color = _translucentBackground ? _translucentColor : new Color(1f, 1f, 1f, 0f);
                background.raycastTarget = true;
            }
            for (int i = 0; i < _slotViews.Count; i++)
            {
                if (_slotViews[i] != null) _slotViews[i].SetFrameVisible(_showSlotFrame);
            }
        }

        // 꺼질 때 진행 중인 애니메이션을 끝 상태로 보낸다
        private void OnDisable()
        {
            UITween.Stop(this, ref _drawerRoutine);
            _dragMode = DragMode.None;
            _progress = _isExpanded ? 1f : 0f;
            ApplyProgress();
        }

        // 맵의 배치 슬롯 목록으로 슬롯 UI를 만든다 (위에서 아래로, 스크롤은 맨 위로)
        public void Build(IReadOnlyList<PlacementSlot> slots)
        {
            ClearSlots();
            if (_slotPrefab == null || _slotRoot == null)
            {
                Debug.LogError("[ObjectListView] Slot Prefab(ObjectSlotView)과 Slot Root를 연결해야 합니다.");
                return;
            }

            for (int i = 0; i < slots.Count; i++)
            {
                PlaceableTile tile = slots[i].Tile;
                if (tile == null) continue;

                ObjectSlotView slot = Instantiate(_slotPrefab, _slotRoot);
                RectTransform rect = slot.RectTransform;
                rect.anchorMin = TopCenter;
                rect.anchorMax = TopCenter;
                rect.pivot = TopCenter;
                rect.anchoredPosition = new Vector2(0f, -(_padding + _slotSpacing * _slotViews.Count));

                // List Icon이 비어 있는 타일은 맵 그림(Sprite)으로 대신한다 (배치 미리보기와 같은 규칙)
                slot.SetIcon(tile.ListIcon != null ? tile.ListIcon : tile.Sprite);
                slot.Clicked += () => ObjectSelected?.Invoke(tile);
                slot.SetCount(slots[i].Count);
                slot.CanvasGroup.alpha = 1f;

                _slotViews.Add(slot);
                _tiles.Add(tile);
            }

            _slotRoot.sizeDelta = new Vector2(_slotRoot.sizeDelta.x, ContentHeight());
            ApplyStyle();
            _scroll = 0f;
            ApplyScroll();
            ApplyRaycastBlocking();
            SetSelected(null);
        }

        // 슬롯 아이콘을 바꾼다 (지금 맵의 모델로 찍은 아이콘)
        public void SetIcon(PlaceableTile tile, Sprite sprite)
        {
            int index = _tiles.IndexOf(tile);
            if (index >= 0 && sprite != null) _slotViews[index].SetIcon(sprite);
        }

        // 슬롯의 남은 수량을 표시한다
        public void SetCount(PlaceableTile tile, int remaining)
        {
            int index = _tiles.IndexOf(tile);
            if (index >= 0) _slotViews[index].SetCount(remaining);
        }

        // 예전 서랍의 남은 개수 합계 배지용. 새 서랍에는 배지가 없어 아무 일도 하지 않는다
        public void SetTotal(int total)
        {
        }

        // 선택된 슬롯을 강조한다
        public void SetSelected(PlaceableTile tile)
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].SetSelected(tile != null && _tiles[i] == tile);
        }

        // 슬롯 조작 가능 여부를 바꾼다 (손잡이는 항상 누를 수 있다)
        public void SetInteractable(bool interactable)
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].SetInteractable(interactable);
        }

        // 화면 좌표 아래의 슬롯 오브젝트를 찾는다. 다 열렸고, 스크롤 영역 안에 보이는 슬롯만 찾는다
        public bool TryGetTileAt(Vector2 screenPosition, out PlaceableTile tile)
        {
            tile = null;
            if (!_isExpanded || _progress < 1f || _dragMode != DragMode.None) return false;
            if (_viewport != null && !RectTransformUtility.RectangleContainsScreenPoint(_viewport, screenPosition, _uiCamera)) return false;

            for (int i = 0; i < _slotViews.Count; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_slotViews[i].RectTransform, screenPosition, _uiCamera))
                {
                    tile = _tiles[i];
                    return true;
                }
            }
            return false;
        }

        // 손잡이 탭: 반대 상태로 바꾸고 알린다
        private void HandleToggleClicked()
        {
            SetExpanded(!_isExpanded, true);
        }

        // 끌기 문턱은 EventSystem 기본값을 쓴다 (짧게 누르면 탭)
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
        }

        // 끌기 시작: 슬롯 위에서 시작했으면 배치 드래그(입력 라우터)에 맡기고, 아니면 처음 움직인 방향으로 서랍 밀기 또는 스크롤을 정한다
        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragMode = DragMode.None;
            if (TryGetTileAt(eventData.pressPosition, out _)) return;

            Vector2 delta = eventData.position - eventData.pressPosition;
            bool overHandle = _toggleButton != null
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_toggleButton.transform, eventData.pressPosition, eventData.pressEventCamera);
            bool sideways = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
            if (overHandle || sideways || !_isExpanded)
            {
                _dragMode = DragMode.Slide;
                UITween.Stop(this, ref _drawerRoutine);
                _dragStartProgress = _progress;
                // 끄는 동안 슬롯은 누르지 못한다
                SetSlotsBlocking(false);
            }
            else
            {
                _dragMode = DragMode.Scroll;
            }
        }

        // 끄는 중: 서랍은 손가락을 따라 옆으로, 스크롤은 손가락을 따라 위아래로
        public void OnDrag(PointerEventData eventData)
        {
            float scale = CanvasScale();
            if (_dragMode == DragMode.Slide)
            {
                float width = Panel.rect.width;
                if (width <= 0f) return;
                // 오른쪽으로 끌면 닫힌다
                float dx = (eventData.position.x - eventData.pressPosition.x) / scale;
                _progress = Mathf.Clamp01(_dragStartProgress - dx / width);
                ApplyProgress();
            }
            else if (_dragMode == DragMode.Scroll)
            {
                // 위로 끌면 아래 슬롯이 올라온다
                ScrollBy(eventData.delta.y / scale);
            }
        }

        // 끌기 끝: 서랍은 마지막으로 민 방향(없으면 가까운 쪽)으로 붙는다
        public void OnEndDrag(PointerEventData eventData)
        {
            DragMode mode = _dragMode;
            _dragMode = DragMode.None;
            if (mode != DragMode.Slide) return;

            bool open = Mathf.Abs(eventData.delta.x) > 0.5f ? eventData.delta.x < 0f : _progress >= 0.5f;
            SetExpanded(open, open != _isExpanded);
        }

        // 마우스 휠: 위로 굴리면 위쪽 슬롯이 보인다
        public void OnScroll(PointerEventData eventData)
        {
            if (!_isExpanded) return;
            ScrollBy(-eventData.scrollDelta.y * _wheelStep);
        }

        // 서랍을 열거나 닫는다. 남은 거리만큼만 시간을 쓰고, notify면 바뀐 상태를 알린다
        private void SetExpanded(bool expanded, bool notify)
        {
            _isExpanded = expanded;
            UITween.Stop(this, ref _drawerRoutine);
            ApplyRaycastBlocking();
            if (notify) ExpandedChanged?.Invoke(_isExpanded);

            float from = _progress;
            float to = expanded ? 1f : 0f;
            float duration = _duration * Mathf.Abs(to - from);
            if (!isActiveAndEnabled || duration <= 0f)
            {
                _progress = to;
                ApplyProgress();
                return;
            }

            _drawerRoutine = UITween.Play(this, duration, UIEase.EaseOut, eased =>
            {
                _progress = Mathf.LerpUnclamped(from, to, eased);
                ApplyProgress();
            }, () =>
            {
                _drawerRoutine = null;
                _progress = to;
                ApplyProgress();
            });
        }

        // 열린 상태에서만 슬롯이 터치를 받는다 (닫는 즉시 막는다)
        private void ApplyRaycastBlocking()
        {
            SetSlotsBlocking(_isExpanded);
        }

        private void SetSlotsBlocking(bool blocking)
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].CanvasGroup.blocksRaycasts = blocking;
        }

        // 서랍 위치(닫히면 자기 폭만큼 오른쪽으로 나감)와 손잡이 꺾쇠 방향을 정한다. 0과 1에서는 위치가 정수다
        private void ApplyProgress()
        {
            RectTransform panel = Panel;
            float x = Mathf.Lerp(panel.rect.width, 0f, _progress);
            float panelX = _progress <= 0f || _progress >= 1f ? Mathf.Round(x) : x;
            panel.anchoredPosition = new Vector2(panelX, panel.anchoredPosition.y);
            // 손잡이는 서랍 판이 밀려난 만큼 반대로 옮겨 화면 제자리에 둔다 (서랍 맨 아래 칸 자리)
            if (_fixedHandle && _handleRect != null && _handleRect.parent == panel) _handleRect.anchoredPosition = _handleHome - new Vector2(panelX, 0f);

            // 닫힘 = 왼쪽(180°)을 가리켜 "열기", 열림 = 오른쪽(0°)을 가리켜 "닫기"
            if (_caret != null)
            {
                _caret.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(180f, 0f, _progress) - _caretSpriteAngle);
                // 닫힘(맵 위) = 흰색, 열림(밝은 서랍 위) = 남색. 여는 동안 같이 섞인다
                if (_caretGraphic == null) _caretGraphic = _caret.GetComponent<Graphic>();
                if (_caretGraphic != null) _caretGraphic.color = Color.Lerp(_caretClosedColor, _caretOpenColor, _progress);
            }
        }

        // 스크롤을 움직이고 범위 안으로 자른다 (0 = 맨 위)
        private void ScrollBy(float amount)
        {
            _scroll += amount;
            ApplyScroll();
        }

        private void ApplyScroll()
        {
            if (_slotRoot == null) return;
            float viewHeight = _viewport != null ? _viewport.rect.height : 0f;
            float max = Mathf.Max(0f, ContentHeight() - viewHeight);
            _scroll = Mathf.Clamp(_scroll, 0f, max);
            _slotRoot.anchoredPosition = new Vector2(_slotRoot.anchoredPosition.x, Mathf.Round(_scroll));
        }

        // 슬롯 전체 높이 (위아래 여백 포함)
        private float ContentHeight()
        {
            if (_slotViews.Count == 0) return 0f;
            float slotHeight = _slotViews[0].RectTransform.rect.height;
            return _padding * 2f + _slotSpacing * (_slotViews.Count - 1) + slotHeight;
        }

        private float CanvasScale()
        {
            return _rootCanvas != null && _rootCanvas.scaleFactor > 0f ? _rootCanvas.scaleFactor : 1f;
        }

        // 이전 맵의 슬롯을 지운다
        private void ClearSlots()
        {
            for (int i = 0; i < _slotViews.Count; i++)
            {
                if (_slotViews[i] != null) Destroy(_slotViews[i].gameObject);
            }
            _slotViews.Clear();
            _tiles.Clear();
        }
    }
}
