// 역할: 시범용 단조 블록으로, 지나가는 공의 재질을 바꾼다(강화).
// 의존: GridObject(상속), BallModel, BallMaterial
// 템플릿 스크립트입니다.

using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using Pioneer.Sound;

namespace Pioneer.Templet
{
    // 단조 블록 (기본: 쇠 재질로 강화)
    public class ForgeObject : GridObject
    {
        [SerializeField] private BallMaterial _material = BallMaterial.Iron;
        private ObjectSound objectSound;

        public void Awake()
        {
            objectSound = GetComponent<ObjectSound>();
        }

        // 공의 재질을 이 블록의 재질로 바꾼다 (막지 않고 이동도 그대로 둔다)
        public override void ApplyState(BallModel model)
        {   
            objectSound.PlayInteractionSound();
            model.SetMaterial(_material);
        }
    }
}
