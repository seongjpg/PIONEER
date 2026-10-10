// 역할: 월드 카드(진척도·잠금)와 타이틀로 돌아가기 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 카드 수는 MapContainer의 월드 수에 맞춰 Controller가 만든다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 월드 선택 View
    public class WorldSelectView : MonoBehaviour
    {
        [SerializeField] private RectTransform _cardRoot;
        [SerializeField] private Button _cardPrefab;
        [SerializeField] private Button _backButton;

        public event Action<int> WorldSelected;
        public event Action BackClicked;

        // 버튼 리스너 연결
        private void Awake() { }

        // 월드 수만큼 카드를 준비한다
        public void BuildCards(int worldCount) => throw new NotImplementedException();

        // 카드 하나의 이름·진척도·잠금 상태를 표시한다
        public void SetCard(int worldIndex, string worldName, int clearedCount, int mapCount, bool unlocked) => throw new NotImplementedException();

        // 화면 표시 여부를 바꾼다
        public void SetVisible(bool visible) => throw new NotImplementedException();
    }
}
