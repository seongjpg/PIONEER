// 역할: 월드 카드 v3 하나(번호만, 열림·잠김)를 표시하고 탭을 알린다 (명세 4.3).
// 의존: Button, Image, TMP_Text (탭을 이벤트로 WorldSelectView에 알린다)
// 비고: WorldSelectView가 두 장을 만들어 번갈아 쓴다(넘길 때 나가는 카드와 들어오는 카드).
//       잠긴 카드는 버튼을 꺼서 탭해도 반응이 없다(명세 4.1). Button Transition은 None이라 눌림 색이 상태 색을 덮지 않는다.
//       테마(명세 4.3, 7장): 열린 카드 번호는 deep, 테마 막대(48×5)는 main이고 잠긴 카드는 50%. 테마가 없으면 번호 ink, 막대 숨김.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 카드 View
    [RequireComponent(typeof(RectTransform))]
    public class WorldCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _border;
        [SerializeField] private TMP_Text _numberLabel;
        [SerializeField] private GameObject _shadow;
        [SerializeField] private Graphic _themeBar;
        [SerializeField, Range(0f, 1f)] private float _lockedThemeBarAlpha = 0.5f;

        [Header("상태 색 (명세 4.3)")]
        [SerializeField] private Color _openBackground = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _openBorder = new Color32(0xd0, 0xde, 0xe7, 0xff);
        [SerializeField] private Color _openNumber = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField] private Color _lockedBackground = new Color32(0xa9, 0xbc, 0xcb, 0xff);
        [SerializeField] private Color _lockedBorder = new Color32(0x98, 0xad, 0xbd, 0xff);
        [SerializeField] private Color _lockedNumber = new Color32(0x56, 0x69, 0x7a, 0xbf);

        private int _worldIndex;

        public event Action<int> Clicked;

        public int WorldIndex => _worldIndex;
        public RectTransform RectTransform => (RectTransform)transform;

        // 버튼 리스너 연결
        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_worldIndex));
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
        }
    }
}
