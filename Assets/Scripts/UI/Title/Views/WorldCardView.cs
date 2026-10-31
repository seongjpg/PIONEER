// 역할: 월드 카드 하나의 번호·이름·진척도·진행 바·잠금 상태를 표시하고 탭을 알린다.
// 의존: Button, Image, TMP_Text (탭을 이벤트로 WorldSelectView에 알린다)
// 비고: 카드 프리팹에 붙이며, WorldSelectView가 월드 수만큼 복제한다. 진행 바는 Fill의 Anchor Max X를 진행률로 둔다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 카드 View
    [RequireComponent(typeof(Button))]
    public class WorldCardView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Sprite _unlockedSprite;
        [SerializeField] private Sprite _lockedSprite;
        [SerializeField] private TMP_Text _numberLabel;
        [SerializeField] private TMP_Text _nameLabel;
        [SerializeField] private TMP_Text _progressLabel;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private GameObject _lockIcon;
        [SerializeField] private Color _textColor = new Color32(0x2F, 0x3E, 0x4A, 0xFF);
        [SerializeField] private Color _lockedTextColor = new Color32(0x56, 0x69, 0x7A, 0xFF);

        private Button _button;
        private int _worldIndex;

        public event Action<int> Clicked;

        // 버튼 캐싱과 리스너 연결
        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => Clicked?.Invoke(_worldIndex));
        }

        // 카드 하나의 내용을 채운다 (번호는 1부터 두 자리로 표시)
        public void SetCard(int worldIndex, string worldName, int clearedCount, int mapCount, bool unlocked)
        {
            _worldIndex = worldIndex;

            Color textColor = unlocked ? _textColor : _lockedTextColor;
            SetText(_numberLabel, (worldIndex + 1).ToString("00"), textColor);
            SetText(_nameLabel, worldName, textColor);
            SetText(_progressLabel, $"{clearedCount} / {mapCount}", _lockedTextColor);

            if (_progressFill != null)
            {
                Vector2 anchorMax = _progressFill.anchorMax;
                anchorMax.x = mapCount > 0 ? (float)clearedCount / mapCount : 0f;
                _progressFill.anchorMax = anchorMax;
            }

            if (_background != null)
            {
                Sprite sprite = unlocked ? _unlockedSprite : _lockedSprite;
                if (sprite != null) _background.sprite = sprite;
            }

            if (_lockIcon != null) _lockIcon.SetActive(!unlocked);
            if (_button == null) _button = GetComponent<Button>();
            _button.interactable = unlocked;
        }

        // 글자와 색을 채운다 (칸이 비어 있으면 건너뜀)
        private static void SetText(TMP_Text label, string text, Color color)
        {
            if (label == null) return;
            label.text = text;
            label.color = color;
        }
    }
}