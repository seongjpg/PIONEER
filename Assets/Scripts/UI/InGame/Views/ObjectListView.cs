// 역할: 배치 가능한 오브젝트 슬롯과 남은 수량, 선택 상태를 표시한다.
// 의존: PlacementSlot·PlaceableTile(Objects) (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 슬롯 프리팹은 Button이며 자식에 "Icon"(Image)과 수량 TMP_Text를 둔다. 드래그 판정은 InGameInputRouter가 한다.
using System;
using System.Collections.Generic;
using Pioneer.Objects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 오브젝트 목록 View
    public class ObjectListView : MonoBehaviour
    {
        // 슬롯 프리팹에서 아이콘 Image를 찾을 자식 이름
        private const string IconChildName = "Icon";

        [SerializeField] private RectTransform _slotRoot;
        [SerializeField] private Button _slotPrefab;
        [SerializeField] private Camera _uiCamera;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _selectedColor = new Color(0.7f, 0.7f, 0.7f, 1f);

        private readonly List<Button> _slotButtons = new List<Button>();
        private readonly List<TMP_Text> _countLabels = new List<TMP_Text>();
        private readonly List<PlaceableTile> _tiles = new List<PlaceableTile>();

        public event Action<PlaceableTile> ObjectSelected;

        // 맵의 배치 슬롯 목록으로 슬롯 UI를 만든다
        public void Build(IReadOnlyList<PlacementSlot> slots)
        {
            ClearSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                PlaceableTile tile = slots[i].Tile;
                if (tile == null) continue;

                Button button = Instantiate(_slotPrefab, _slotRoot);
                Transform icon = button.transform.Find(IconChildName);
                if (icon != null && icon.TryGetComponent(out Image iconImage)) iconImage.sprite = tile.ListIcon;
                button.onClick.AddListener(() => ObjectSelected?.Invoke(tile));

                _slotButtons.Add(button);
                _countLabels.Add(button.GetComponentInChildren<TMP_Text>());
                _tiles.Add(tile);
                SetCount(tile, slots[i].Count);
            }
            SetSelected(null);
        }

        // 슬롯의 남은 수량을 표시한다
        public void SetCount(PlaceableTile tile, int remaining)
        {
            int index = _tiles.IndexOf(tile);
            if (index < 0 || _countLabels[index] == null) return;
            _countLabels[index].text = remaining.ToString();
        }

        // 선택된 슬롯을 강조한다
        public void SetSelected(PlaceableTile tile)
        {
            for (int i = 0; i < _slotButtons.Count; i++)
            {
                Image background = _slotButtons[i].image;
                if (background != null) background.color = _tiles[i] == tile ? _selectedColor : _normalColor;
            }
        }

        // 목록 조작 가능 여부를 바꾼다
        public void SetInteractable(bool interactable)
        {
            for (int i = 0; i < _slotButtons.Count; i++) _slotButtons[i].interactable = interactable;
        }

        // 화면 좌표 아래의 슬롯 오브젝트를 찾는다
        public bool TryGetTileAt(Vector2 screenPosition, out PlaceableTile tile)
        {
            for (int i = 0; i < _slotButtons.Count; i++)
            {
                RectTransform rect = (RectTransform)_slotButtons[i].transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, _uiCamera))
                {
                    tile = _tiles[i];
                    return true;
                }
            }
            tile = null;
            return false;
        }

        // 이전 맵의 슬롯을 지운다
        private void ClearSlots()
        {
            for (int i = 0; i < _slotButtons.Count; i++) Destroy(_slotButtons[i].gameObject);
            _slotButtons.Clear();
            _countLabels.Clear();
            _tiles.Clear();
        }
    }
}