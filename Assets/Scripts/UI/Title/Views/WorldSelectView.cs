// 역할: 월드 카드 목록과 타이틀로 돌아가기 버튼을 표시한다.
// 의존: WorldCardView, CanvasGroup (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 카드 수는 MapContainer의 월드 수에 맞춰 Controller가 정하며, 이미 만든 카드는 다시 쓴다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 선택 View
    [RequireComponent(typeof(CanvasGroup))]
    public class WorldSelectView : MonoBehaviour
    {
        [SerializeField] private RectTransform _cardRoot;
        [SerializeField] private WorldCardView _cardPrefab;
        [SerializeField] private Button _backButton;

        private readonly List<WorldCardView> _cards = new List<WorldCardView>();
        private CanvasGroup _canvasGroup;

        public event Action<int> WorldSelected;
        public event Action BackClicked;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _backButton.onClick.AddListener(() => BackClicked?.Invoke());
        }

        // 월드 수만큼 카드를 준비한다 (모자라면 만들고, 남으면 숨긴다)
        public void BuildCards(int worldCount)
        {
            while (_cards.Count < worldCount)
            {
                WorldCardView card = Instantiate(_cardPrefab, _cardRoot);
                card.Clicked += index => WorldSelected?.Invoke(index);
                _cards.Add(card);
            }

            for (int i = 0; i < _cards.Count; i++) _cards[i].gameObject.SetActive(i < worldCount);
        }

        // 카드 하나의 이름·진척도·잠금 상태를 표시한다
        public void SetCard(int worldIndex, string worldName, int clearedCount, int mapCount, bool unlocked)
        {
            if (worldIndex < 0 || worldIndex >= _cards.Count) return;
            _cards[worldIndex].SetCard(worldIndex, worldName, clearedCount, mapCount, unlocked);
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