// 역할: Title 씬 UI가 공유하는 선택 월드 상태를 보관하고 진척도를 조회한다.
// 의존: GameManager(진척도·해금·마지막 플레이 월드), MapContainer·MapRegistry(월드·맵 개수, 월드 이름)
// 비고: MVC의 Model이며 MonoBehaviour가 아닌 순수 클래스다.
using System;

namespace Pioneer.UI
{
    // Title 씬의 선택 월드와 진척도 조회 창구
    public class TitleModel
    {
        private readonly GameManager _gameManager;
        private int _selectedWorld = -1;

        public event Action<int> SelectedWorldChanged;

        public int SelectedWorld => _selectedWorld;

        private MapContainer Container => _gameManager.MapContainer;

        // GameManager를 받아 모델을 만든다
        public TitleModel(GameManager gameManager)
        {
            _gameManager = gameManager;
        }

        // 월드를 선택한다
        public void SelectWorld(int worldIndex)
        {
            if (_selectedWorld == worldIndex) return;
            _selectedWorld = worldIndex;
            SelectedWorldChanged?.Invoke(_selectedWorld);
        }

        // 월드 선택을 해제한다
        public void ClearSelection()
        {
            SelectWorld(-1);
        }

        // 전체 월드 수를 반환한다
        public int GetWorldCount()
        {
            return Container != null ? Container.WorldCount : 0;
        }

        // 해당 월드의 이름을 반환한다
        public string GetWorldName(int worldIndex)
        {
            MapRegistry world = Container != null ? Container.GetWorld(worldIndex) : null;
            return world != null ? world.WorldName : string.Empty;
        }

        // 월드 선택에 처음 보여 줄 월드: 마지막으로 플레이한 월드, 없으면 첫 월드 (명세 10장 11번, 사용자 결정 2026-11-14)
        public int GetInitialWorld()
        {
            int world = _gameManager.GetLastPlayedWorld();
            return world >= 0 && world < GetWorldCount() ? world : 0;
        }

        // 월드 번호: 월드 이름의 숫자(W_003 → 3), 숫자가 없으면 순서 번호(1부터). 카드 글자와 테마 연결에 쓴다
        public int GetWorldNumber(int worldIndex)
        {
            string name = GetWorldName(worldIndex);
            int value = 0;
            bool hasDigit = false;
            foreach (char c in name)
            {
                if (c < '0' || c > '9') continue;
                hasDigit = true;
                value = value * 10 + (c - '0');
            }
            return hasDigit ? value : worldIndex + 1;
        }

        // 카드에 보일 월드 번호 글자
        public string GetWorldNumberLabel(int worldIndex)
        {
            return GetWorldNumber(worldIndex).ToString();
        }

        // 해당 월드의 맵 개수를 반환한다
        public int GetMapCount(int worldIndex)
        {
            return Container != null ? Container.GetMapCount(worldIndex) : 0;
        }

        // 해당 월드에서 클리어한 맵 개수를 반환한다
        public int GetClearedCount(int worldIndex)
        {
            return _gameManager.GetClearedCount(worldIndex);
        }

        // 해당 월드의 해금 여부를 반환한다
        public bool IsWorldUnlocked(int worldIndex)
        {
            return _gameManager.IsWorldUnlocked(worldIndex);
        }

        // 해당 맵의 해금 여부를 반환한다
        public bool IsMapUnlocked(int worldIndex, int mapIndex)
        {
            return _gameManager.IsMapUnlocked(worldIndex, mapIndex);
        }

        // 해당 맵의 클리어 여부를 반환한다
        public bool IsMapCleared(int worldIndex, int mapIndex)
        {
            return _gameManager.IsMapCleared(worldIndex, mapIndex);
        }
    }
}