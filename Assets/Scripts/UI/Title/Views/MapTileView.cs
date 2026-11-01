// 역할: 맵 타일 하나를 클리어·현재(열림)·잠금 상태로 표시하고 탭을 알린다.
// 의존: Button, Image, TMP_Text (탭을 이벤트로 MapSelectView에 알린다)
// 비고: 타일 프리팹에 붙이며, MapSelectView가 맵 수만큼 복제한다. 열렸지만 클리어하지 않은 맵은 현재 맵 모양으로 표시한다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 맵 타일 View
    [RequireComponent(typeof(Button))]
    public class MapTileView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Sprite _clearedSprite;
        [SerializeField] private Sprite _currentSprite;
        [SerializeField] private Sprite _lockedSprite;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private GameObject _checkIcon;
        [SerializeField] private GameObject _playIcon;
        [SerializeField] private GameObject _lockIcon;
        [SerializeField] private Color _clearedTextColor = new Color32(0x2F, 0x3E, 0x4A, 0xFF);
        [SerializeField] private Color _currentTextColor = Color.white;
        [SerializeField] private Color _lockedTextColor = new Color32(0x56, 0x69, 0x7A, 0xFF);

        private Button _button;
        private int _mapIndex;

        public event Action<int> Clicked;

        // 버튼 캐싱과 리스너 연결
        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => Clicked?.Invoke(_mapIndex));
        }

        // 타일 하나의 글자와 상태를 채운다
        public void SetTile(int mapIndex, string label, bool cleared, bool unlocked)
        {
            _mapIndex = mapIndex;
            bool current = unlocked && !cleared;

            if (_label != null)
            {
                _label.text = label;
                _label.color = cleared ? _clearedTextColor : current ? _currentTextColor : _lockedTextColor;
            }

            if (_background != null)
            {
                Sprite sprite = cleared ? _clearedSprite : current ? _currentSprite : _lockedSprite;
                if (sprite != null) _background.sprite = sprite;
            }

            if (_checkIcon != null) _checkIcon.SetActive(cleared);
            if (_playIcon != null) _playIcon.SetActive(current);
            if (_lockIcon != null) _lockIcon.SetActive(!unlocked);

            if (_button == null) _button = GetComponent<Button>();
            _button.interactable = unlocked;
        }
    }
}