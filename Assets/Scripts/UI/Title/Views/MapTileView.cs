// 역할: 레벨 타일 하나(92×92, "{월드}-{맵}")를 활성·비활성으로 표시하고 탭을 알린다 (명세 5.3).
// 의존: Button, Image, TMP_Text (탭을 이벤트로 MapSelectView에 알린다)
// 비고: MapSelectView가 맵 수만큼 복제한다. 클리어 표시는 아직 없어서 클리어한 맵도 활성 모양이다 (명세 10장 10번, 사용자 결정 2026-11-14).
//       비활성 타일은 버튼을 꺼서 눌리지 않는다. Button Transition은 None이라 눌림 색이 상태 색을 덮지 않는다.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 레벨 타일 View
    public class MapTileView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _border;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private GameObject _shadow;

        [Header("상태 색 (명세 5.3)")]
        [SerializeField] private Color _activeBackground = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _activeBorder = new Color32(0xd0, 0xde, 0xe7, 0xff);
        [SerializeField] private Color _activeText = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField] private Color _inactiveBackground = new Color32(0xa9, 0xbc, 0xcb, 0xff);
        [SerializeField] private Color _inactiveBorder = new Color32(0x98, 0xad, 0xbd, 0xff);
        [SerializeField] private Color _inactiveText = new Color32(0x56, 0x69, 0x7a, 0xbf);

        private int _mapIndex;

        public event Action<int> Clicked;

        // 버튼 리스너 연결
        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_mapIndex));
        }

        // 타일 하나의 글자와 상태를 채운다 (cleared는 클리어 표시를 정하면 쓴다)
        public void SetTile(int mapIndex, string label, bool cleared, bool unlocked)
        {
            _mapIndex = mapIndex;
            if (_label != null)
            {
                _label.text = label;
                _label.color = unlocked ? _activeText : _inactiveText;
            }
            if (_background != null) _background.color = unlocked ? _activeBackground : _inactiveBackground;
            if (_border != null) _border.color = unlocked ? _activeBorder : _inactiveBorder;
            if (_shadow != null) _shadow.SetActive(unlocked);
            if (_button != null) _button.interactable = unlocked;
        }
    }
}
