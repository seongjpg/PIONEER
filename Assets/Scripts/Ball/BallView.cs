// 역할: 공의 외관과 별 획득·사망 이펙트, 출발 방향 화살표를 연출한다.
// BallController가 호출하며, 게임 상태에는 관여하지 않는다.

using System;
using UnityEngine;

namespace Pioneer.Ball
{
    // 공 외관과 연출
    public class BallView : MonoBehaviour
    {
        [SerializeField] private MeshRenderer _bodyMesh;
        [SerializeField] private Material _porcelainFinish;
        [SerializeField] private Material _ironFinish;
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private SpriteRenderer _starEffect;// 애니메이션 연출을 사용할 예정이므로 SpriteRender는 수정할 예정
        [SerializeField] private SpriteRenderer _deathEffect;// 애니메이션 연출을 사용할 예정이므로 SpriteRender는 수정할 예정
        [SerializeField] private Transform _directionArrow;

        // 재질과 그 재질일 때 보일 스프라이트 한 쌍
        [Serializable]
        private struct MaterialSprite
        {
            public BallMaterial material;
            public Sprite sprite;
        }

        [SerializeField] private MaterialSprite[] _materialSprites;

        // 재질에 맞는 스프라이트로 공 외관을 바꾼다 (목록에 없으면 그대로 둔다)
        public void ShowMaterial(BallMaterial material)
        {
            if (_bodyMesh)
            {
                Material finish = material switch
                {
                    BallMaterial.Normal => _porcelainFinish,
                    BallMaterial.Iron => _ironFinish,
                    _ => null
                };
                if (finish && _bodyMesh.sharedMaterial != finish) _bodyMesh.sharedMaterial = finish;
            }

            if (_spriteRenderer == null || _materialSprites == null) return;

            for (int i = 0; i < _materialSprites.Length; i++)
            {
                if (_materialSprites[i].material != material) continue;

                _spriteRenderer.sprite = _materialSprites[i].sprite;
                return;
            }
        }

        // 별 획득 연출을 재생한다
        public void PlayStarCollected() { }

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