// 역할: 배치·제거·이동·전체 초기화를 실행·취소 가능한 명령으로 정의한다.
// 의존: MapRoot(Objects)
// 비고: PlacementController가 실행하며 이력은 보관하지 않는다. 구현체는 이번 범위에서 제외한다.
using Pioneer.Objects;

namespace Pioneer.UI
{
    // 배치 명령 계약
    public interface IPlacementCommand
    {
        // 맵에 명령을 반영한다
        bool Execute(MapRoot map);

        // 맵에서 명령을 되돌린다
        void Undo(MapRoot map);
    }
}
