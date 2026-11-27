// 역할: 사망 오브젝트로, 공이 닿으면 사망시키고 사망 연출 동안 공이 z축으로 낙하하는 모습을 보여준다.
// 의존: GridObject(상속), BallModel, BallController(낙하 대상·연출 진행도), ObjectSound
// 맵 외곽 사망 블록과 가시에 쓴다. 가시처럼 낙하가 어울리지 않으면 _playFall을 끈다.
using System.Collections;
using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    // 사망 블록·가시
    public class BorderObject : GridObject
    {
        [SerializeField] private bool _playFall = true;
        [SerializeField] private bool _allowsProjectiles;
        [SerializeField] private float _fallDistance = 3f;
        [SerializeField] private Vector3 _fallDirection = Vector3.forward;

        private ObjectSound _objectSound;
        private BallController _touchingBall;

        internal bool AllowsProjectiles => _allowsProjectiles;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        // 닿은 공을 기억해 두었다가 사망 시 낙하 대상으로 쓴다
        private void OnTriggerEnter2D(Collider2D other)
        {
            BallController ball = other.GetComponentInParent<BallController>();
            if (ball != null) _touchingBall = ball;
        }

        // 공을 사망시키고, 사망 연출이 시작되면 낙하를 재생한다 (연출 후 InGameManager가 정지 처리)
        public override void ApplyState(BallModel model)
        {
            if (_objectSound != null) _objectSound.PlayInteractionSound();
            model.Kill();

            if (!_playFall || _touchingBall == null || _touchingBall.Model != model || !_touchingBall.IsDying) return;
            StartCoroutine(PlayFall(_touchingBall));
        }

        // 공의 사망 연출 진행도에 맞춰 점점 빨라지게 낙하시킨다 (정지·스폰 복귀는 BallController가 위치를 되돌린다)
        private IEnumerator PlayFall(BallController ball)
        {
            Transform target = ball.transform;
            Vector3 start = target.position;
            Vector3 offset = _fallDirection.normalized * _fallDistance;

            while (ball != null && ball.IsDying)
            {
                float progress = ball.DeathProgress;
                target.position = start + offset * (progress * progress);
                yield return null;
            }
        }
    }
}
