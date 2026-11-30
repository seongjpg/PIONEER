// 역할: 맵에 귀속된 별 획득 목표. MapLoader가 맵을 연결할 때 공에 전달한다.
using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.Objects
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Pioneer/Map Star Goal")]
    public sealed class MapStarGoal : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("이 맵을 클리어하기 위해 획득해야 하는 별 개수")]
        private int _requiredStarCount = BallModel.DefaultRequiredStarCount;

        public int RequiredStarCount => Mathf.Max(1, _requiredStarCount);

        private void OnValidate()
        {
            _requiredStarCount = Mathf.Max(1, _requiredStarCount);
        }
    }
}
