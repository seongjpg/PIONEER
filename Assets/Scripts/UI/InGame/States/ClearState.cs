// 역할: 맵의 별 획득 목표를 달성한 뒤의 클리어 상태로, 배치 입력을 막는다.
// 의존: InGameState(상속), InGameManager
// 비고: UI를 직접 다루지 않고 InGameManager의 Cleared 이벤트로만 알리며, 정지하면 편집 상태로 돌아간다.

namespace Pioneer.UI
{
    // 클리어 상태
    public class ClearState : InGameState
    {
        public override bool CanEditPlacement => false;

        // 클리어 상태를 만든다
        public ClearState(InGameManager manager) : base(manager) { }

        // 클리어를 알린다 (공은 BallController가 이미 멈춘 상태)
        public override void Enter()
        {
            Manager.NotifyCleared();
        }
    }
}