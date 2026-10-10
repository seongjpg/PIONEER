// 역할: 공이 움직이는 실행 상태로, 배치 입력을 막는다.
// 의존: InGameState(상속), InGameManager, MapRoot(Objects), BallController(Ball)
// 비고: 진입 시 맵 상태를 저장하고, 종료 시 공을 멈추고 맵 상태를 복원한다.
using System;

namespace Pioneer.UI
{
    // 실행 상태
    public class RunState : InGameState
    {
        public override bool CanEditPlacement => false;

        // 실행 상태를 만든다
        public RunState(InGameManager manager) : base(manager) => throw new NotImplementedException();

        // 맵 상태를 저장하고 출발 방향으로 공을 출발시킨다
        public override void Enter() => throw new NotImplementedException();

        // 공을 멈추고 맵 상태를 복원한다
        public override void Exit() => throw new NotImplementedException();
    }
}
