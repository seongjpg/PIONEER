using UnityEngine;

namespace Pioneer.Objects
{
    // 이동체가 실제 이동 방향만 제공한다. zero는 방향 없음이다.
    public interface IDirectionalInteractor
    {
        Vector2Int InteractionDirection { get; }
    }

}
