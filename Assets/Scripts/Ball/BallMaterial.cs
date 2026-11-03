// 역할: 공의 재질 종류다. 재질마다 오브젝트와 닿았을 때의 기능이 다르다.
// 새 강화 기믹은 여기에 값을 추가하고, 반응할 오브젝트에서 재질을 확인한다.

namespace Pioneer.Ball
{
    // 공 재질
    public enum BallMaterial
    {
        Normal, // 기본 공
        Iron,   // 쇠 공: 파괴 가능 벽을 한 번에 부수고 지나간다
    }
}
