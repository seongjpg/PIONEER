// 역할: 배치·제거·이동과 출발 방향 선택을 허용하는 편집 상태다.
// 의존: InGameState(상속), InGameManager, PlacementController
// 비고: 실행을 정지하면 이 상태로 돌아온다.
using System;

namespace Pioneer.UI
{
    // 편집 상태
    public class EditState : InGameState
    {
        public override bool CanEditPlacement => true;

        // 편집 상태를 만든다
        public EditState(InGameManager manager) : base(manager) => throw new NotImplementedException();

        // 배치 입력을 켠다
        public override void Enter() => throw new NotImplementedException();

        // 배치 입력을 끈다
        public override void Exit() => throw new NotImplementedException();
    }
}
