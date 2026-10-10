// 역할: 맵 타일(클리어·다음·잠금)과 월드로 돌아가기 버튼을 표시한다.
// 의존: 없음 (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 타일 수는 선택 월드의 맵 개수에 맞춰 Controller가 만든다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 맵 선택 View
    public class MapSelectView : MonoBehaviour
    {
        [SerializeField] private RectTransform _tileRoot;
        [SerializeField] private Button _tilePrefab;
        [SerializeField] private Button _backButton;

        public event Action<int> MapSelected;
        public event Action BackClicked;

        // 버튼 리스너 연결
        private void Awake() { }

        // 월드 이름과 진척도를 머리말에 표시한다
        public void SetHeader(string worldName, int clearedCount, int mapCount) => throw new NotImplementedException();

        // 맵 수만큼 타일을 준비한다
        public void BuildTiles(int mapCount) => throw new NotImplementedException();

        // 타일 하나의 클리어·다음·잠금 상태를 표시한다
        public void SetTile(int mapIndex, bool cleared, bool isNext, bool unlocked) => throw new NotImplementedException();

        // 화면 표시 여부를 바꾼다
        public void SetVisible(bool visible) => throw new NotImplementedException();
    }
}
