// 역할: 오브젝트 슬롯 하나의 아이콘, 남은 개수 배지, 상태(기본·선택·소진)를 표시하고 클릭을 알린다.
// 의존: 없음 (ObjectListView가 만들고 Clicked를 구독한다)
// 비고: 색 기본값은 명세 3.3 "오브젝트 슬롯" 표의 값이다. 상태는 애니메이션 없이 바로 바뀐다.
//       소진(개수 0)은 선택보다 우선하며 누를 수 없다. 선택 해제 규칙은 PlacementController가 가진다.
//       Button의 Transition은 None으로 둬야 상태 색이 명세 그대로 보인다 (색 틴트가 배경을 덮어쓰지 않게).
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 오브젝트 슬롯 View
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class ObjectSlotView : MonoBehaviour
    {
        [Header("부품")]
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _border;
        [SerializeField] private Graphic[] _ticks;
        [SerializeField] private Image _icon;
        [SerializeField] private Image _badge;
        [SerializeField] private TMP_Text _countLabel;
        [SerializeField] private GameObject _selectGlow;

        [Header("테두리 스프라이트 (기본·소진 1px, 선택 2px)")]
        [SerializeField] private Sprite _borderNormalSprite;
        [SerializeField] private Sprite _borderSelectedSprite;

        [Header("상태 색 (명세 3.3)")]
        [SerializeField] private Color _backgroundNormal = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _backgroundSelected = new Color32(0xff, 0xf6, 0xf1, 0xff);
        [SerializeField] private Color _backgroundExhausted = new Color32(0xee, 0xf3, 0xf6, 0xff);
        [SerializeField] private Color _lineColor = new Color32(0xd0, 0xde, 0xe7, 0xff);
        [SerializeField] private Color _accentColor = new Color32(0xe8, 0x70, 0x40, 0xff);
        [SerializeField] private Color _mutedColor = new Color32(0xa1, 0xb8, 0xc9, 0xff);
        [SerializeField] private Color _inkColor = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField, Range(0f, 1f)] private float _exhaustedIconAlpha = 0.4f;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private int _count;
        private bool _isSelected;
        private bool _isInteractable = true;
        // 칸 배경·테두리·눈금을 보일지 (서랍 시안 비교용). 꺼도 배경은 투명하게만 해서 누르는 범위는 그대로다
        private bool _frameVisible = true;

        public event Action Clicked;

        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : _rectTransform = (RectTransform)transform;
        public CanvasGroup CanvasGroup => _canvasGroup != null ? _canvasGroup : _canvasGroup = GetComponent<CanvasGroup>();
        public bool IsExhausted => _count <= 0;

        // 참조 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _ = RectTransform;
            _ = CanvasGroup;
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        // 슬롯 아이콘을 정한다 (PlaceableTile.ListIcon)
        public void SetIcon(Sprite sprite)
        {
            if (_icon == null) return;
            _icon.sprite = sprite;
            _icon.enabled = sprite != null;
        }

        // 남은 개수를 표시하고, 0이면 소진 상태로 바꾼다
        public void SetCount(int count)
        {
            _count = Mathf.Max(count, 0);
            if (_countLabel != null) _countLabel.text = _count.ToString();
            Refresh();
        }

        // 선택 상태를 바꾼다
        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            Refresh();
        }

        // 외부(편집 가능 여부)에서 정한 조작 가능 여부를 바꾼다. 소진이면 이 값과 관계없이 누를 수 없다
        public void SetInteractable(bool interactable)
        {
            _isInteractable = interactable;
            Refresh();
        }

        // 칸 배경·테두리·눈금을 보이거나 숨긴다 (아이콘·수량·선택 표시는 그대로)
        public void SetFrameVisible(bool visible)
        {
            _frameVisible = visible;
            Refresh();
        }

        // 프레임이 숨겨져 있으면 알파를 0으로 만든다
        private Color Frame(Color color)
        {
            if (!_frameVisible) color.a = 0f;
            return color;
        }

        // 현재 개수·선택·조작 가능 여부로 모든 부품의 모양을 다시 정한다
        private void Refresh()
        {
            bool exhausted = IsExhausted;
            bool selected = _isSelected && !exhausted;

            if (_button != null) _button.interactable = _isInteractable && !exhausted;

            if (_background != null)
            {
                _background.color = Frame(exhausted ? _backgroundExhausted : selected ? _backgroundSelected : _backgroundNormal);
            }

            if (_border != null)
            {
                Sprite sprite = selected ? _borderSelectedSprite : _borderNormalSprite;
                if (sprite != null) _border.sprite = sprite;
                // 프레임을 숨겨도 선택 테두리는 보인다 (어떤 칸을 골랐는지 알 수 있게)
                _border.color = selected ? _accentColor : Frame(_lineColor);
            }

            if (_ticks != null)
            {
                Color tickColor = selected ? _accentColor : Frame(_mutedColor);
                for (int i = 0; i < _ticks.Length; i++)
                {
                    if (_ticks[i] != null) _ticks[i].color = tickColor;
                }
            }

            if (_icon != null)
            {
                Color iconColor = _icon.color;
                iconColor.a = exhausted ? _exhaustedIconAlpha : 1f;
                _icon.color = iconColor;
            }

            if (_badge != null) _badge.color = exhausted ? _mutedColor : _inkColor;
            if (_selectGlow != null) _selectGlow.SetActive(selected);
        }
    }
}
