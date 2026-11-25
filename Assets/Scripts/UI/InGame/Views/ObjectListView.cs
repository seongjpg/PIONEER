// 역할: 배치 가능한 오브젝트 슬롯을 서랍으로 표시한다. 토글로 펼치고 접으며, 남은 수량·선택 상태·남은 개수 합계를 보여 준다.
// 의존: ObjectSlotView, UITween, PlacementSlot·PlaceableTile(Objects) (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 명세 3.3(목록 토글 버튼)과 3.4(서랍 동작)를 따른다. 드래그 판정은 InGameInputRouter가 한다.
//       슬롯은 _slotRoot 아래에 만들고, 앞 슬롯이 위에 그려지도록 형제 순서를 뒤집는다(D, C, B, A).
//       토글은 _slotRoot의 마지막 자식으로 두면 슬롯 위에 그려진다. 슬롯 수는 고정하지 않고 72 간격으로 늘린다.
//       합계 계산은 InGameUIController가 하고, 이 View는 SetTotal로 받은 숫자만 표시한다.
using System;
using System.Collections.Generic;
using Pioneer.Objects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 오브젝트 서랍 View
    public class ObjectListView : MonoBehaviour
    {
        // 슬롯과 토글의 앵커·피벗: 왼쪽 가운데 (명세 3.4)
        private static readonly Vector2 LeftMiddle = new Vector2(0f, 0.5f);

        [Header("슬롯")]
        [SerializeField] private RectTransform _slotRoot;
        [SerializeField] private ObjectSlotView _slotPrefab;
        [SerializeField] private Camera _uiCamera;

        [Header("목록 토글 버튼")]
        [SerializeField] private Button _toggleButton;
        [SerializeField] private Graphic _toggleBackground;
        [SerializeField] private Graphic _toggleBorder;
        [SerializeField] private Graphic[] _toggleGridCells;
        [SerializeField] private RectTransform _caret;
        [SerializeField] private Graphic[] _caretGraphics;
        [SerializeField] private Graphic _toggleLed;
        [SerializeField] private Graphic _totalBadge;
        [SerializeField] private TMP_Text _totalLabel;

        [Header("서랍 배치와 시간 (명세 3.4)")]
        [SerializeField] private float _firstSlotX = 68f;
        [SerializeField] private float _slotSpacing = 72f;
        [SerializeField] private float _duration = 0.28f;
        [SerializeField] private float _caretExpandedAngle = 180f;

        [Header("토글 색 (명세 3.3, 접힘 → 펼침)")]
        [SerializeField] private Color _backgroundCollapsed = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _backgroundExpanded = new Color32(0x2f, 0x3e, 0x4a, 0xff);
        [SerializeField] private Color _borderCollapsed = new Color32(0xd0, 0xde, 0xe7, 0xff);
        [SerializeField] private Color _borderExpanded = new Color32(0xd0, 0xde, 0xe7, 0x00);
        [SerializeField] private Color _gridCollapsed = new Color32(0x56, 0x69, 0x7a, 0xff);
        [SerializeField] private Color _gridExpanded = new Color32(0xff, 0xff, 0xff, 0xff);
        [SerializeField] private Color _caretCollapsed = new Color32(0xa1, 0xb8, 0xc9, 0xff);
        [SerializeField] private Color _caretExpanded = new Color(1f, 1f, 1f, 0.6f);
        [SerializeField] private Color _ledCollapsed = new Color32(0xe8, 0x70, 0x40, 0x00);
        [SerializeField] private Color _ledExpanded = new Color32(0xe8, 0x70, 0x40, 0xff);

        [Header("남은 개수 배지 색 (명세 3.3)")]
        [SerializeField] private Color _badgeColor = new Color32(0xe8, 0x70, 0x40, 0xff);
        [SerializeField] private Color _badgeEmptyColor = new Color32(0xa1, 0xb8, 0xc9, 0xff);

        private readonly List<ObjectSlotView> _slotViews = new List<ObjectSlotView>();
        private readonly List<PlaceableTile> _tiles = new List<PlaceableTile>();

        [Header("처음 상태")]
        [SerializeField, Tooltip("체크하면 맵이 시작될 때 서랍이 펼쳐져 있습니다.")] private bool _startExpanded = true;

        private bool _isExpanded;
        // 0 = 접힘, 1 = 펼침. 곡선을 적용한 현재 모양 값이며, 애니메이션 도중 반대로 누르면 이 값에서 돌아간다
        private float _progress;
        private Coroutine _drawerRoutine;

        public event Action<PlaceableTile> ObjectSelected;
        // 토글을 눌러 서랍을 펼치거나 접음 (true = 펼침)
        public event Action<bool> ExpandedChanged;

        public bool IsExpanded => _isExpanded;

        // 토글 리스너 연결과 처음 모양(접힘) 적용
        private void Awake()
        {
            if (_toggleButton != null) _toggleButton.onClick.AddListener(HandleToggleClicked);
            // 처음 상태를 애니메이션 없이 바로 적용한다 (기본: 펼침)
            _isExpanded = _startExpanded;
            _progress = _startExpanded ? 1f : 0f;
            ApplyRaycastBlocking();
            ApplyProgress(_progress);
        }

        // 꺼질 때 진행 중인 애니메이션을 끝 상태로 보낸다
        private void OnDisable()
        {
            if (_drawerRoutine == null) return;
            UITween.Stop(this, ref _drawerRoutine);
            _progress = _isExpanded ? 1f : 0f;
            ApplyProgress(_progress);
        }

        // 맵의 배치 슬롯 목록으로 슬롯 UI를 만든다
        public void Build(IReadOnlyList<PlacementSlot> slots)
        {
            ClearSlots();
            if (_slotPrefab == null || _slotRoot == null)
            {
                Debug.LogError("[ObjectListView] Slot Prefab(ObjectSlotView)과 Slot Root를 연결해야 합니다.");
                return;
            }
            if (_slotRoot.GetComponent<LayoutGroup>() != null)
            {
                Debug.LogWarning("[ObjectListView] Slot Root에 LayoutGroup이 있으면 서랍 위치를 덮어씁니다. LayoutGroup을 지우세요.");
            }

            for (int i = 0; i < slots.Count; i++)
            {
                PlaceableTile tile = slots[i].Tile;
                if (tile == null) continue;

                ObjectSlotView slot = Instantiate(_slotPrefab, _slotRoot);
                // 앞 슬롯(A)이 뒤 슬롯 위에 그려지도록 새 슬롯을 맨 앞으로 보낸다. 토글은 계속 마지막에 남는다
                slot.transform.SetAsFirstSibling();
                RectTransform rect = slot.RectTransform;
                rect.anchorMin = LeftMiddle;
                rect.anchorMax = LeftMiddle;
                rect.pivot = LeftMiddle;

                // List Icon이 비어 있는 타일은 맵 그림(Sprite)으로 대신한다 (배치 미리보기와 같은 규칙)
                slot.SetIcon(tile.ListIcon != null ? tile.ListIcon : tile.Sprite);
                slot.Clicked += () => ObjectSelected?.Invoke(tile);
                slot.SetCount(slots[i].Count);

                _slotViews.Add(slot);
                _tiles.Add(tile);
            }

            ApplyRaycastBlocking();
            ApplyProgress(_progress);
            SetSelected(null);
        }

        // 슬롯의 남은 수량을 표시한다
        public void SetCount(PlaceableTile tile, int remaining)
        {
            int index = _tiles.IndexOf(tile);
            if (index >= 0) _slotViews[index].SetCount(remaining);
        }

        // 토글 배지에 모든 슬롯의 남은 개수 합을 표시한다 (0이면 muted 색). 배지 오브젝트를 지우면 아무 일도 하지 않는다
        public void SetTotal(int total)
        {
            if (_totalLabel != null) _totalLabel.text = total.ToString();
            if (_totalBadge != null) _totalBadge.color = total > 0 ? _badgeColor : _badgeEmptyColor;
        }

        // 선택된 슬롯을 강조한다
        public void SetSelected(PlaceableTile tile)
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].SetSelected(tile != null && _tiles[i] == tile);
        }

        // 슬롯 조작 가능 여부를 바꾼다 (토글은 항상 누를 수 있다)
        public void SetInteractable(bool interactable)
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].SetInteractable(interactable);
        }

        // 화면 좌표 아래의 슬롯 오브젝트를 찾는다
        // 다 펼쳐졌을 때만 찾는다. 접혀 있거나 펼치는 중이면 슬롯이 토글 뒤에 있거나 거의 투명하다
        public bool TryGetTileAt(Vector2 screenPosition, out PlaceableTile tile)
        {
            tile = null;
            if (!_isExpanded || _progress < 1f) return false;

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

        // 토글 버튼: 서랍을 반대 상태로 바꾸고 알린다
        private void HandleToggleClicked()
        {
            SetExpanded(!_isExpanded);
            ExpandedChanged?.Invoke(_isExpanded);
        }

        // 서랍을 펼치거나 접는다. 애니메이션 도중이면 현재 모양에서 반대 방향으로 돌아간다
        private void SetExpanded(bool expanded)
        {
            _isExpanded = expanded;
            UITween.Stop(this, ref _drawerRoutine);
            ApplyRaycastBlocking();

            float from = _progress;
            float to = expanded ? 1f : 0f;
            // 남은 거리만큼만 시간을 쓴다 (끝까지 가는 데 0.28초)
            float duration = _duration * Mathf.Abs(to - from);
            if (!isActiveAndEnabled || duration <= 0f)
            {
                _progress = to;
                ApplyProgress(_progress);
                return;
            }

            _drawerRoutine = UITween.Play(this, duration, UIEase.EaseInOut, eased =>
            {
                _progress = Mathf.LerpUnclamped(from, to, eased);
                ApplyProgress(_progress);
            }, () =>
            {
                // 부동소수점 오차 없이 끝 값(0 또는 1)과 정수 위치로 맞춘다
                _drawerRoutine = null;
                _progress = to;
                ApplyProgress(_progress);
            });
        }

        // 펼침 상태에서만 슬롯이 터치를 받는다 (접는 즉시 막는다)
        private void ApplyRaycastBlocking()
        {
            for (int i = 0; i < _slotViews.Count; i++) _slotViews[i].CanvasGroup.blocksRaycasts = _isExpanded;
        }

        // 모양 값(0~1)으로 슬롯 위치·투명도와 토글 모양을 정한다. 0과 1에서는 위치가 정수다
        private void ApplyProgress(float progress)
        {
            for (int i = 0; i < _slotViews.Count; i++)
            {
                ObjectSlotView slot = _slotViews[i];
                float expandedX = _firstSlotX + _slotSpacing * i;
                slot.RectTransform.anchoredPosition = new Vector2(Mathf.LerpUnclamped(0f, expandedX, progress), 0f);
                slot.CanvasGroup.alpha = Mathf.Clamp01(progress);
            }

            float t = Mathf.Clamp01(progress);
            if (_toggleBackground != null) _toggleBackground.color = Color.Lerp(_backgroundCollapsed, _backgroundExpanded, t);
            if (_toggleBorder != null) _toggleBorder.color = Color.Lerp(_borderCollapsed, _borderExpanded, t);
            SetColors(_toggleGridCells, Color.Lerp(_gridCollapsed, _gridExpanded, t));
            SetColors(_caretGraphics, Color.Lerp(_caretCollapsed, _caretExpanded, t));
            if (_caret != null) _caret.localEulerAngles = new Vector3(0f, 0f, _caretExpandedAngle * t);
            if (_toggleLed != null) _toggleLed.color = Color.Lerp(_ledCollapsed, _ledExpanded, t);
        }

        // 여러 Graphic에 같은 색을 입힌다
        private static void SetColors(Graphic[] graphics, Color color)
        {
            if (graphics == null) return;
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null) graphics[i].color = color;
            }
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
