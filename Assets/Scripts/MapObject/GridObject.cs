// 역할: 격자 위 모든 오브젝트의 기반으로, 공의 이동 변경과 상태 변경 계약을 함께 가진다.
// 의존: IBallMovementChanger·IBallStateChanger(구현), MapRoot, BallMovement·BallModel
// 기본 구현이 있는 가상 메서드를 두고 실제 오브젝트가 필요한 것만 재정의하며, 적용 순서는 BallController가 정한다.

using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.Objects
{
    // 모든 격자 오브젝트의 기반 클래스
    public abstract class GridObject : MonoBehaviour, IBallMovementChanger, IBallStateChanger
    {
        private MapRoot _map;

        public Vector3Int Cell { get; private set; }
        public bool IsPlacedByPlayer { get; private set; }
        protected MapRoot Map => _map;

        // 공을 막는 오브젝트인지 반환한다 (기본: 통과, 벽 등은 true로 재정의)
        public virtual bool IsSolid => false;
        internal virtual bool BlocksLaser => IsSolid;

        // 소속 맵과 칸을 정하고 칸 중앙에 놓은 뒤 맵에 등록한다
        public void Initialize(MapRoot map, Vector3Int cell, bool isPlacedByPlayer)
        {
            _map = map;
            IsPlacedByPlayer = isPlacedByPlayer;
            MoveToCell(cell);
            map.Register(this);
        }

        protected void MoveToCell(Vector3Int cell)
        {
            Cell = cell;
            transform.position = _map.MapGrid.CellToWorldCenter(cell);
        }

        // 파괴될 때 맵 등록을 해제한다
        protected virtual void OnDestroy()
        {
            if (_map != null) _map.Unregister(this);
        }

        // 공에 적용할 이동 방식을 반환한다 (기본: 현재 이동 유지)
        public virtual BallMovement CreateMovement(BallMovement current)
        {
            return current;
        }

        // 공의 Model 상태를 바꾼다 (기본: 변화 없음)
        public virtual void ApplyState(BallModel model) { }

        // 다른 오브젝트가 보낸 신호를 받는다 (기본: 무시)
        public virtual void ReceiveSignal(GridObject sender) { }

        // 맵의 다른 오브젝트에 신호를 보낸다
        protected void SendSignal()
        {
            if (_map != null) _map.BroadcastSignal(this);
        }

        // 런 시작 전 상태를 저장한다
        public virtual void SaveRunState() { }

        // 런 종료 후 상태를 복원한다
        public virtual void RestoreRunState() { }
    }
}
