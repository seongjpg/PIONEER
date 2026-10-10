// 역할: InGame 상태의 진입·종료와 배치 입력 허용 여부를 정의한다.
// 의존: InGameManager
// 비고: 상태는 편집·실행·클리어 3가지이며, 실패 상태는 없다.
using System;

namespace Pioneer.UI
{
    // InGame 상태 기반 클래스
    public abstract class InGameState
    {
        protected readonly InGameManager Manager;

        public abstract bool CanEditPlacement { get; }

        // 상태가 제어할 InGameManager를 받는다
        protected InGameState(InGameManager manager) => throw new NotImplementedException();

        // 상태 진입 시 처리
        public virtual void Enter() => throw new NotImplementedException();

        // 상태 종료 시 처리
        public virtual void Exit() => throw new NotImplementedException();
    }
}
