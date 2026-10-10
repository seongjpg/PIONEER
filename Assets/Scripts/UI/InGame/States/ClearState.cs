// 역할: 별 3개를 모두 얻은 뒤의 클리어 상태로, 모든 입력을 막는다.
// 의존: InGameState(상속), InGameManager
// 비고: UI를 직접 다루지 않고 InGameManager의 Cleared 이벤트로만 알린다.
using System;

namespace Pioneer.UI
{
    // 클리어 상태
    public class ClearState : InGameState
    {
        public override bool CanEditPlacement => false;

        // 클리어 상태를 만든다
        public ClearState(InGameManager manager) : base(manager) => throw new NotImplementedException();

        // 공을 멈추고 클리어를 알린다
        public override void Enter() => throw new NotImplementedException();

        // 다음 맵 이동 전 정리한다
        public override void Exit() => throw new NotImplementedException();
    }
}
