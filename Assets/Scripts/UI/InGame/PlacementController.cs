// 역할: 탭·드래그·길게 누름 입력을 배치·제거·위치 변경 명령으로 바꿔 실행한다.
// 의존: InGameInputRouter(구독), CameraController(좌표 변환), IPlacementCommand, MapRoot·PlaceableTile(Objects)
// 비고: 편집 상태에서만 동작하며, 맵이 바뀌면 SetMap으로 대상을 교체한다. 실행 취소 이력은 두지 않는다.
using System;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 배치 입력 처리와 명령 실행
    public class PlacementController : MonoBehaviour
    {
        [SerializeField] private InGameInputRouter _inputRouter;
        [SerializeField] private CameraController _cameraController;

        private MapRoot _map;
        private PlaceableTile _selectedTile;
        private PlaceableTile _draggingTile;
        private Vector3Int? _movingFromCell;
        private bool _isEditable;

        public event Action<PlaceableTile> SelectionChanged;

        public PlaceableTile SelectedTile => _selectedTile;

        // 입력 이벤트 구독
        private void OnEnable() { }

        // 입력 이벤트 구독 해제
        private void OnDisable() { }

        // 배치 대상 맵을 바꾼다
        public void SetMap(MapRoot map) => throw new NotImplementedException();

        // 편집 가능 여부를 바꾼다
        public void SetEditable(bool editable) => throw new NotImplementedException();

        // 탭-탭 배치용으로 오브젝트를 선택하거나 해제한다
        public void Select(PlaceableTile tile) => throw new NotImplementedException();

        // 리스트에서 시작된 드래그 대상을 정한다
        public void BeginListDrag(PlaceableTile tile) => throw new NotImplementedException();

        // 명령을 맵에 실행한다
        public bool Execute(IPlacementCommand command) => throw new NotImplementedException();

        // 배치한 오브젝트를 모두 제거한다
        public void ResetAll() => throw new NotImplementedException();

        // 맵 탭: 배치된 칸이면 제거, 선택 중이면 배치
        private void HandleMapTapped(Vector2 screenPosition) => throw new NotImplementedException();

        // 맵 길게 누름: 배치된 오브젝트의 위치 변경 시작
        private void HandleMapLongPressed(Vector2 screenPosition) => throw new NotImplementedException();

        // 위치 변경 드래그 종료: 놓은 칸으로 이동
        private void HandleMapLongPressDragEnded(Vector2 screenPosition) => throw new NotImplementedException();

        // 리스트 드래그 종료: 놓은 칸에 배치
        private void HandleListDragEnded(Vector2 screenPosition) => throw new NotImplementedException();

        // 화면 좌표를 맵 칸 좌표로 바꾼다
        private Vector3Int ScreenToCell(Vector2 screenPosition) => throw new NotImplementedException();
    }
}
