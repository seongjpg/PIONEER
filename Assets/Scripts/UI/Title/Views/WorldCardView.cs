// 역할: 월드 카드 v3 하나(번호만, 열림·잠김)를 표시하고 탭을 알린다 (명세 4.3).
// 의존: Button, Image, TMP_Text, EventSystem (탭을 이벤트로 WorldSelectView에 알린다)
// 비고: WorldSelectView가 두 장을 만들어 번갈아 쓴다(넘길 때 나가는 카드와 들어오는 카드).
//       잠긴 카드는 버튼을 꺼서 탭해도 반응이 없다(명세 4.1). Button Transition은 None이라 눌림 색이 상태 색을 덮지 않는다.
//       테마(명세 4.3, 7장): 열린 카드 번호는 deep, 테마 막대(48×5)는 main이고 잠긴 카드는 50%. 테마가 없으면 번호 ink, 막대 숨김.
//       평소에는 번호 글자만 보이고, 포인터가 카드 위에 있을 때만 카드 틀(배경, 테두리, 그림자, 테마 막대)이 나타난다 (사용자 결정 2026-11-14).
//       틀은 CanvasRenderer 투명도로만 숨겨서 배경 Image가 계속 터치를 받는다. 터치 기기에서는 누르고 있는 동안만 틀이 보인다.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 카드 View
    [RequireComponent(typeof(RectTransform))]
    public class WorldCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _border;
        [SerializeField] private TMP_Text _numberLabel;
        [SerializeField] private GameObject _shadow;
        [SerializeField] private Graphic _themeBar;
        [SerializeField, Range(0f, 1f)] private float _lockedThemeBarAlpha = 0.5f;

        [Header("카드 틀 (포인터를 올리면 보임)")]
        [SerializeField, Tooltip("끄면 예전처럼 카드 틀이 항상 보입니다.")] private bool _showFrameOnHoverOnly = true;
        [SerializeField] private float _hoverFadeDuration = 0.12f;

        [Header("상태 색 (명세 4.3)")]
        [SerializeField] private Color _openBackground = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _openBorder = new Color32(0xd0, 0xde, 0xe7, 0xff);
        [SerializeField] private Color _openNumber = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField] private Color _lockedBackground = new Color32(0xa9, 0xbc, 0xcb, 0xff);
        [SerializeField] private Color _lockedBorder = new Color32(0x98, 0xad, 0xbd, 0xff);
        [SerializeField] private Color _lockedNumber = new Color32(0x56, 0x69, 0x7a, 0xbf);

        private readonly List<Graphic> _frame = new List<Graphic>();
        private int _worldIndex;
        private bool _isHovered;

        public event Action<int> Clicked;

        public int WorldIndex => _worldIndex;
        public RectTransform RectTransform => (RectTransform)transform;

        // 버튼 리스너 연결, 카드 틀 부품 모으기, 처음 모양(틀 숨김)
        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_worldIndex));

            AddFrame(_background);
            AddFrame(_border);
            AddFrame(_shadow != null ? _shadow.GetComponent<Graphic>() : null);
            AddFrame(_themeBar);
            ApplyFrame(0f);
        }

        // 꺼지면 포인터가 떠난 것으로 보고 틀을 바로 숨긴다 (넘기기로 숨겨진 카드가 틀을 단 채 다시 나오지 않게)
        private void OnDisable()
        {
            _isHovered = false;
            ApplyFrame(0f);
        }

        // 포인터가 카드 위로 들어옴: 틀을 보인다
        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            ApplyFrame(_hoverFadeDuration);
        }

        // 포인터가 카드를 떠남: 틀을 숨긴다
        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            ApplyFrame(_hoverFadeDuration);
        }

        // 카드 하나의 번호와 열림 여부를 표시한다. 테마가 있으면 열린 카드 번호는 deep, 테마 막대는 main(잠기면 50%)
        public void SetCard(int worldIndex, string numberLabel, bool unlocked, WorldTheme? theme = null)
        {
            _worldIndex = worldIndex;
            if (_numberLabel != null)
            {
                _numberLabel.text = numberLabel;
                _numberLabel.color = !unlocked ? _lockedNumber : theme.HasValue ? theme.Value.Deep : _openNumber;
            }
            if (_themeBar != null)
            {
                _themeBar.gameObject.SetActive(theme.HasValue);
                if (theme.HasValue)
                {
                    Color bar = theme.Value.Main;
                    bar.a = unlocked ? 1f : _lockedThemeBarAlpha;
                    _themeBar.color = bar;
                }
            }
            if (_background != null) _background.color = unlocked ? _openBackground : _lockedBackground;
            if (_border != null) _border.color = unlocked ? _openBorder : _lockedBorder;
            if (_shadow != null) _shadow.SetActive(unlocked);
            if (_button != null) _button.interactable = unlocked;
            // 다시 켠 부품에도 지금 틀 상태를 맞춘다
            ApplyFrame(0f);
        }

        // 틀 부품 목록에 넣는다 (비어 있으면 건너뜀)
        private void AddFrame(Graphic graphic)
        {
            if (graphic != null && !_frame.Contains(graphic)) _frame.Add(graphic);
        }

        // 포인터 상태에 맞춰 틀의 투명도를 바꾼다 (duration이 0이면 바로)
        private void ApplyFrame(float duration)
        {
            float alpha = !_showFrameOnHoverOnly || _isHovered ? 1f : 0f;
            for (int i = 0; i < _frame.Count; i++)
            {
                Graphic graphic = _frame[i];
                if (graphic == null) continue;
                if (duration > 0f && graphic.isActiveAndEnabled) graphic.CrossFadeAlpha(alpha, duration, true);
                else graphic.canvasRenderer.SetAlpha(alpha);
            }
        }
    }
}
