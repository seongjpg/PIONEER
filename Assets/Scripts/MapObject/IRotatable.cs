// 역할: 편집 중 플레이어가 회전시킬 수 있는 격자 오브젝트의 계약을 정의한다.
// 의존: 없음 (MapRoot가 칸별 상태를 저장하고, UI는 이 인터페이스로만 회전을 요청한다)
// 비고: 지금 구현한 오브젝트는 없다(반사판은 방향별 에셋으로 고정, 사용자 결정). 이후 슈팅 블록 같은 4방향 오브젝트가 상태 0~3으로 구현한다.
//       오브젝트가 다시 만들어져도 MapRoot가 상태를 다시 적용한다. 구현한 오브젝트가 없으면 회전 아이콘은 나오지 않는다.
namespace Pioneer.Objects
{
    // 회전 가능한 오브젝트
    public interface IRotatable
    {
        // 회전 가능한지 (지금은 항상 true. 이후 오브젝트별 조건용)
        bool CanRotate { get; }

        // 저장용 상태값. 반사판은 isSlash ? 1 : 0, 4방향 오브젝트는 0~3
        int RotationState { get; }

        // 편집 중 한 단계 회전한다 (반사판: isSlash 반전)
        void Rotate();

        // 저장해 둔 상태값을 모양과 값에 반영한다 (Rotate 없이 바로 적용)
        void ApplyRotationState(int state);
    }
}
