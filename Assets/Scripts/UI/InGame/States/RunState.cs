// 역할: 공이 움직이는 실행 상태로, 배치 입력을 막는다.
// 의존: InGameState(상속), InGameManager, MapRoot(Objects), BallController(Ball)
// 비고: 진입 시 맵 상태를 저장하고 공을 출발시킨다. 공 정지와 맵 복원은 InGameManager.Stop이 맡는다.

namespace Pioneer.UI
{
    // 실행 상태
    public class RunState : InGameState
    {
        public override bool CanEditPlacement => false;

        // 실행 상태를 만든다
        public RunState(InGameManager manager) : base(manager) { }

        // 맵 상태를 저장하고 출발 방향으로 공을 출발시킨다
        public override void Enter()
        {
            Manager.MapLoader.CurrentMap.SaveRunState();
            Manager.Ball.Launch(Manager.StartDirection);
        }
    }
}