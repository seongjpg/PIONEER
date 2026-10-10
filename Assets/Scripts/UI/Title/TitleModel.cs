// 역할: Title 씬 UI가 공유하는 선택 월드 상태를 보관하고 진척도를 조회한다.
// 의존: GameManager(진척도·해금), MapContainer(월드·맵 개수)
// 비고: MVC의 Model이며 MonoBehaviour가 아닌 순수 클래스다.
using System;

namespace Pioneer.UI
{
    // Title 씬의 선택 월드와 진척도 조회 창구
    public class TitleModel
    {
        private readonly GameManager _gameManager;
        private int _selectedWorld;

        public event Action<int> SelectedWorldChanged;

        public int SelectedWorld => _selectedWorld;

        // GameManager를 받아 모델을 만든다
        public TitleModel(GameManager gameManager) => throw new NotImplementedException();

        // 월드를 선택한다
        public void SelectWorld(int worldIndex) => throw new NotImplementedException();

        // 월드 선택을 해제한다
        public void ClearSelection() => throw new NotImplementedException();

        // 전체 월드 수를 반환한다
        public int GetWorldCount() => throw new NotImplementedException();

        // 해당 월드의 이름을 반환한다
        public string GetWorldName(int worldIndex) => throw new NotImplementedException();

        // 해당 월드의 맵 개수를 반환한다
        public int GetMapCount(int worldIndex) => throw new NotImplementedException();

        // 해당 월드에서 클리어한 맵 개수를 반환한다
        public int GetClearedCount(int worldIndex) => throw new NotImplementedException();

        // 해당 월드의 해금 여부를 반환한다
        public bool IsWorldUnlocked(int worldIndex) => throw new NotImplementedException();

        // 해당 맵의 해금 여부를 반환한다
        public bool IsMapUnlocked(int worldIndex, int mapIndex) => throw new NotImplementedException();

        // 해당 맵의 클리어 여부를 반환한다
        public bool IsMapCleared(int worldIndex, int mapIndex) => throw new NotImplementedException();
    }
}
