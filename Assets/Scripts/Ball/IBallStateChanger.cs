// 역할: 공과 닿았을 때 공의 Model(별 획득, 사망 등)을 바꾸는 계약이다.
// 의존: BallModel
// 모든 GridObject가 이 인터페이스의 구현체이다..  BallController가 정렬 후 호출한다.
using Pioneer.Ball;

namespace Pioneer.Objects
{
    // 공 상태 변경 계약
    public interface IBallStateChanger
    {
        // 공의 Model 상태를 바꾼다
        void ApplyState(BallModel model);
    }
}
