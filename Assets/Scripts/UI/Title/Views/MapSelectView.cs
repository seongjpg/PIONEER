// 역할: 선택한 월드의 맵 타일 목록(클리어·현재·잠금)과 월드로 돌아가기 버튼을 표시한다.
// 의존: MapTileView, TMP_Text, CanvasGroup (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 타일 수는 선택 월드의 맵 개수에 맞춰 Controller가 정하며, 월드를 바꿔도 이미 만든 타일을 다시 쓴다.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 맵 선택 View
    [RequireComponent(typeof(CanvasGroup))]
    public class MapSelectView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _headingLabel;
        [SerializeField] private TMP_Text _clearedLabel;
        [SerializeField] private RectTransform _tileRoot;
        [SerializeField] private MapTileView _tilePrefab;
        [SerializeField] private Button _backButton;

        private readonly List<MapTileView> _tiles = new List<MapTileView>();
        private CanvasGroup _canvasGroup;
        private int _worldIndex;

        public event Action<int> MapSelected;
        public event Action BackClicked;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _backButton.onClick.AddListener(() => BackClicked?.Invoke());
        }

        // 월드 이름과 진척도를 머리말에 표시한다
        public void SetHeader(string worldName, int clearedCount, int mapCount)
        {
            if (_headingLabel != null) _headingLabel.text = worldName;
            if (_clearedLabel != null) _clearedLabel.text = $"{clearedCount} / {mapCount} 클리어";
        }

        // 해당 월드의 맵 수만큼 타일을 준비한다 (모자라면 만들고, 남으면 숨긴다)
        public void BuildTiles(int worldIndex, int mapCount)
        {
            _worldIndex = worldIndex;

            while (_tiles.Count < mapCount)
            {
                MapTileView tile = Instantiate(_tilePrefab, _tileRoot);
                tile.Clicked += index => MapSelected?.Invoke(index);
                _tiles.Add(tile);
            }

            for (int i = 0; i < _tiles.Count; i++) _tiles[i].gameObject.SetActive(i < mapCount);
        }

        // 타일 하나의 클리어·잠금 상태를 "월드-맵" 라벨과 함께 표시한다 (번호는 1부터)
        public void SetTile(int mapIndex, bool cleared, bool unlocked)
        {
            if (mapIndex < 0 || mapIndex >= _tiles.Count) return;
            _tiles[mapIndex].SetTile(mapIndex, $"{_worldIndex + 1}-{mapIndex + 1}", cleared, unlocked);
        }

        // 화면 표시 여부를 바꾼다 (닫으면 보이지 않고 클릭도 받지 않는다)
        public void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}