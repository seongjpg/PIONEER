// 역할: 시범용 바람 오브젝트로, 바람 Lane을 같이 설치함.
// 의존: GridObject(상속), BallMovement
// 템플릿 스크립트입니다.
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Templet
{
    public class WindObject : GridObject
    {
        [SerializeField] private Vector2Int _direction = Vector2Int.right;
        [SerializeField] private WindLaneCell _lanePrefab;

        private readonly List<WindLaneCell> _lanes = new List<WindLaneCell>();

        public override bool IsSolid => true;
        public Vector2Int Direction => _direction;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        internal void PlayPushSound()
        {
            _objectSound?.PlayInteractionSound();
        }

        public override void SaveRunState()
        {
            BuildLanes();
        }

        public override void RestoreRunState()
        {
            ClearLanes();
        }

        // 해당 칸에 이 선풍기의 결이 있는지 반환한다
        public bool HasLaneAt(Vector3Int cell)
        {
            for (int i = 0; i < _lanes.Count; i++)
            {
                if (_lanes[i] != null && _lanes[i].Cell == cell) return true;
            }
            return false;
        }

        private void BuildLanes()
        {
            ClearLanes();
            Vector3Int step = (Vector3Int)_direction;

            for (Vector3Int cell = Cell + step; Map.MapGrid.IsInside(cell); cell += step)
            {
                GridObject obstacle = Map.GetObjectAt(cell);
                if (obstacle != null && obstacle.IsSolid) break;

                WindLaneCell lane = Instantiate(_lanePrefab, Map.MapGrid.CellToWorldCenter(cell), Quaternion.identity, transform);
                lane.Setup(this, cell);
                _lanes.Add(lane);
            }
        }

        private void ClearLanes()
        {
            for (int i = 0; i < _lanes.Count; i++)
            {
                if (_lanes[i] != null) Destroy(_lanes[i].gameObject);
            }
            _lanes.Clear();
        }
    }
}
