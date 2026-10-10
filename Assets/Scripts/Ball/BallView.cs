// 역할: 공의 외관과 별 획득·사망 이펙트를 연출한다.
// BallController가 호출하며, 게임 상태에는 관여하지 않는다.

using System;
using UnityEngine;

namespace Pioneer.Ball
{
    // 공 외관과 연출
    public class BallView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private SpriteRenderer _starEffect;// 애니메이션 연출을 사용할 예정이므로 SpriteRender는 수정할 예정
        [SerializeField] private SpriteRenderer _deathEffect;// 애니메이션 연출을 사용할 예정이므로 SpriteRender는 수정할 예정

        // 별 획득 연출을 재생한다
        public void PlayStarCollected(int tier) { }

        // 사망 연출을 재생한다
        public void PlayDeath() { }

        // 공 표시 여부를 바꾼다
        public void SetVisible(bool visible) { }
    }
}
