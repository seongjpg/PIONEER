// 역할: 공의 외관과 별 획득·사망 이펙트, 출발 방향 화살표를 연출한다.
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
        [SerializeField] private Transform _directionArrow;

        // 별 획득 연출을 재생한다
        public void PlayStarCollected(int tier) { }

        // 사망 연출을 재생한다
        public void PlayDeath() { }

        // 공 표시 여부를 바꾼다
        public void SetVisible(bool visible) { }

        // 출발 방향 화살표를 보이고 그 방향으로 돌린다 (화살표 기본 모양은 오른쪽을 가리킴)
        public void ShowDirection(Vector2Int direction)
        {
            if (_directionArrow == null) return;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            _directionArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            _directionArrow.gameObject.SetActive(true);
        }

        // 출발 방향 화살표를 숨긴다
        public void HideDirection()
        {
            if (_directionArrow != null) _directionArrow.gameObject.SetActive(false);
        }
    }
}