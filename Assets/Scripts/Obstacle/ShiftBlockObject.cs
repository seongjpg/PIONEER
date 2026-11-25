using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public class ShiftBlockObject : GridObject
    {
        public int switchIndex = 1;
        public Vector2Int _direction = Vector2Int.right;
        public SpriteRenderer _arrowRenderer;
        public Sprite _upSprite;
        public Sprite _downSprite;
        public Sprite _leftSprite;
        public Sprite _rightSprite;

        private Vector3Int _homeCell;
        private bool _hasHomeCell;
        private bool _isOn;
        private bool? _preparedMove;
        private bool _savedIsOn;
        private Vector3Int _savedCell;

        public bool IsOn => _isOn;
        public override bool IsSolid => true;

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
            RefreshArrow();
        }

        private enum MoveState { Pending, Visiting, Allowed, Blocked }

        private sealed class MoveRequest
        {
            public readonly ShiftBlockObject Shift;
            public readonly Vector3Int Target;
            public MoveState State;
            public int NextOccupant;

            public MoveRequest(ShiftBlockObject shift, Vector3Int target)
            {
                Shift = shift;
                Target = target;
            }
        }

        public static void ResolveSwitchMoves(MapRoot map, SwitchObject source)
        {
            bool isOn = source.IsOn;
            // 등록된 비활성 오브젝트도 MapRoot의 신호를 받는다.
            GridObject[] objects = map.GetComponentsInChildren<GridObject>(true);
            var requests = new List<MoveRequest>();
            var occupants = new List<(Vector3Int Cell, MoveRequest Request)>();
            foreach (GridObject gridObject in objects)
            {
                MoveRequest request = null;
                if (gridObject is ShiftBlockObject shift && shift.Map == map && shift.switchIndex == source.index)
                {
                    shift._preparedMove = false;
                    Vector3Int target = shift.GetTargetCell(isOn);
                    if (target != shift.Cell)
                    {
                        request = new MoveRequest(shift, target);
                        requests.Add(request);
                    }
                }

                // 같은 신호를 받는 Toggle은 전환 후의 점유 상태로 판정한다.
                bool isSolid = gridObject is ToggleBlockObject toggle && toggle.switchIndex == source.index
                    ? !toggle.IsOnForSwitch(isOn)
                    : gridObject.IsSolid;
                if (isSolid) occupants.Add((gridObject.Cell, request));
            }

            requests.Sort((a, b) => CompareCells(a.Target, b.Target));
            occupants.Sort((a, b) => CompareCells(a.Cell, b.Cell));
            for (int i = 0; i < requests.Count; i++)
            {
                MoveRequest request = requests[i];
                if ((i > 0 && requests[i - 1].Target == request.Target) ||
                    (i + 1 < requests.Count && requests[i + 1].Target == request.Target))
                {
                    request.State = MoveState.Blocked;
                    continue;
                }

                request.NextOccupant = LowerBound(occupants, request.Target);
            }

            var path = new Stack<MoveRequest>();
            var moveOrder = new List<MoveRequest>();
            foreach (MoveRequest request in requests)
            {
                if (request.State != MoveState.Pending) continue;

                request.State = MoveState.Visiting;
                path.Push(request);
                while (path.Count > 0)
                {
                    MoveRequest current = path.Peek();
                    int index = current.NextOccupant;
                    if (index == occupants.Count || occupants[index].Cell != current.Target)
                    {
                        current.State = MoveState.Allowed;
                        moveOrder.Add(path.Pop());
                        continue;
                    }

                    MoveRequest dependency = occupants[index].Request;
                    // 고정 점유나 순환에 걸리면 이 경로의 뒤쪽도 이동할 수 없다.
                    if (dependency == null || dependency.State == MoveState.Blocked || dependency.State == MoveState.Visiting)
                    {
                        foreach (MoveRequest blocked in path) blocked.State = MoveState.Blocked;
                        path.Clear();
                        break;
                    }

                    current.NextOccupant++;
                    if (dependency.State == MoveState.Allowed) continue;

                    dependency.State = MoveState.Visiting;
                    path.Push(dependency);
                }
            }

            // 점유자가 먼저 칸을 비우면 신호 전달 순서와 관계없이 겹치지 않는다.
            foreach (MoveRequest request in moveOrder)
            {
                request.Shift.MoveAndPlaySound(request.Target);
                request.Shift._preparedMove = true;
            }
        }

        private static int CompareCells(Vector3Int a, Vector3Int b)
        {
            int comparison = a.x.CompareTo(b.x);
            if (comparison != 0) return comparison;
            comparison = a.y.CompareTo(b.y);
            return comparison != 0 ? comparison : a.z.CompareTo(b.z);
        }

        private static int LowerBound(List<(Vector3Int Cell, MoveRequest Request)> cells, Vector3Int target)
        {
            int start = 0;
            int end = cells.Count;
            while (start < end)
            {
                int mid = start + (end - start) / 2;
                if (CompareCells(cells[mid].Cell, target) < 0) start = mid + 1;
                else end = mid;
            }

            return start;
        }

        public bool TrySetOn(bool isOn, bool canMove = true)
        {
            return ApplySwitchState(isOn, canMove ? (bool?)null : false);
        }

        private bool ApplySwitchState(bool isOn, bool? preparedMove)
        {
            Vector3Int target = GetTargetCell(isOn);
            _isOn = isOn;
            RefreshArrow();

            if (Cell == target) return true;
            if (preparedMove == false) return false;

            if (!preparedMove.HasValue)
            {
                foreach (GridObject other in Map.GetComponentsInChildren<GridObject>())
                {
                    if (other != this && other.IsSolid && other.Cell == target) return false;
                }
            }

            MoveAndPlaySound(target);
            return true;
        }

        private void MoveAndPlaySound(Vector3Int target)
        {
            MoveToCell(target);
            _objectSound?.PlayInteractionSound();
        }

        private Vector3Int GetTargetCell(bool isOn)
        {
            if (!_hasHomeCell)
            {
                _homeCell = Cell;
                _hasHomeCell = true;
            }

            return isOn ? _homeCell + (Vector3Int)_direction : _homeCell;
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            return BallMovement.Straight(current.Direction * -1);
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is SwitchObject switchObject && switchObject.index == switchIndex)
            {
                bool? preparedMove = _preparedMove;
                _preparedMove = null;
                ApplySwitchState(switchObject.IsOn, preparedMove);
            }
        }

        // 런 시작 전 켜짐 여부와 칸 위치를 저장한다
        public override void SaveRunState()
        {
            _savedIsOn = _isOn;
            _savedCell = Cell;
        }

        // 런 종료 후 이동 판정 없이 저장한 켜짐 여부와 칸 위치로 되돌린다
        public override void RestoreRunState()
        {
            _isOn = _savedIsOn;
            _preparedMove = null;
            if (Cell != _savedCell) MoveToCell(_savedCell);
            RefreshArrow();
        }

        private void RefreshArrow()
        {
            if (_direction == Vector2Int.up) _arrowRenderer.sprite = _upSprite;
            else if (_direction == Vector2Int.down) _arrowRenderer.sprite = _downSprite;
            else if (_direction == Vector2Int.left) _arrowRenderer.sprite = _leftSprite;
            else if (_direction == Vector2Int.right) _arrowRenderer.sprite = _rightSprite;

            Color color = _arrowRenderer.color;
            color.a = _isOn ? 1f : 0.3f;
            _arrowRenderer.color = color;
        }
    }
}
