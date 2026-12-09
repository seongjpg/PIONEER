// 역할: 빔에 닿은 공을 위치 정렬 없이 사망시킨다.
using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public class LaserBeam : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _endFadePrefab;

        internal SpriteRenderer EndFadePrefab => _endFadePrefab;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            BallController ball = other.GetComponentInParent<BallController>();
            if (ball != null && ball.TryKill())
                _objectSound?.PlayInteractionSound();
        }
    }
}
