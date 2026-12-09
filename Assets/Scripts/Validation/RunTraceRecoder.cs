// 역할: 런 한 번 동안 매 FixedUpdate마다 공·반사 공·발사체가 지나간 칸을 처음 닿은 순서대로 기록하고,
//       플레이어 배치 오브젝트 중 실제로 상호작용한 것을 모은다. 이동 칸 수가 상한을 넘으면 그 스텝에서 공을 멈춘다.
// 의존: MapRoot·MapGrid·GridObject, BallController, LaserObject·LaserBeam, ShiftBlockObject, WindObject·WindCellObject,
//       ProjectileController·ShootingBlockObject, ReverseBallController
// 비고: 에디터 전용. 기록한 칸 순서가 경로 기반 탐색의 후보 칸과 탐색 순서가 된다.
//       후보 칸은 "그 칸에 오브젝트를 놓았다면 영향을 받았을 수 있는 칸"을 넉넉하게(먼저) 잡는다.
//       넉넉하게 잡은 칸은 런 수만 늘리고 정답을 빠뜨리지 않는다.
//       레이저 빔·시프트 블록 이동 칸·바람 결·바람 칸이 밀어낼 칸처럼 공이 닿지 않아도 배치에 영향을 받는 칸은 런 시작 때 미리 넣는다.
#if UNITY_EDITOR
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.ReverseBall;
using Pioneer.Templet;
using UnityEngine;

namespace Pioneer.Validation
{
    // 런 한 번의 추적 기록기
    [DefaultExecutionOrder(-3000)]
    public class RunTraceRecorder : MonoBehaviour
    {
        // 이동 방향 앞쪽으로 넓히는 거리(칸). 오브젝트 콜라이더에 닿기 전에 그 칸을 먼저 기록하기 위한 여유다
        private const float ForwardMargin = 0.3f;
        // 옆 칸이 경계에 겹쳐 잘못 기록되지 않도록 줄이는 거리(칸)
        private const float SideShrink = 0.02f;
        // 한 스텝에 이만큼 넘게 움직이면 순간 이동(포탈·파이프)으로 보고 이동 칸 수에 넣지 않는다
        private const float TeleportThreshold = 0.9f;

        private sealed class Mover
        {
            public Collider2D Collider;
            public Rigidbody2D Body;
            public Vector2 LastPosition;
            public bool HasLast;
        }

        private struct LaserBlockCheck
        {
            public LaserObject Laser;
            public GridObject Placed;
            public int Distance;
        }

        private struct ShiftInfo
        {
            public ShiftBlockObject Shift;
            public Vector3Int Home;
            public Vector3Int Away;
        }

        private MapRoot _map;
        private MapGrid _grid;
        private BallController _ball;
        private readonly Mover _ballMover = new Mover();
        private readonly List<Mover> _reverseBalls = new List<Mover>();
        private readonly Dictionary<Collider2D, Mover> _projectiles = new Dictionary<Collider2D, Mover>();
        private readonly List<Collider2D> _projectileScratch = new List<Collider2D>();
        private bool _hasShooters;

        private readonly Dictionary<Vector3Int, int> _firstSeen = new Dictionary<Vector3Int, int>();
        private readonly List<Vector3Int> _order = new List<Vector3Int>();
        private readonly HashSet<GridObject> _contacted = new HashSet<GridObject>();
        private readonly Dictionary<Vector3Int, GridObject> _placedByCell = new Dictionary<Vector3Int, GridObject>();
        private readonly List<LaserBlockCheck> _laserChecks = new List<LaserBlockCheck>();
        private readonly List<ShiftInfo> _shifts = new List<ShiftInfo>();
        private readonly List<WindCellObject> _windCells = new List<WindCellObject>();
        private readonly List<WindObject> _winds = new List<WindObject>();

        private bool _recording;
        private bool _windLanesChecked;
        private int _maxCells;
        private int _maxSteps;

        public bool IsRecording => _recording;
        public bool Capped { get; private set; }
        public int Steps { get; private set; }
        public float CellsTravelled { get; private set; }
        public IReadOnlyList<Vector3Int> Order => _order;
        public IReadOnlyCollection<GridObject> Contacted => _contacted;

        // 런 시작 직전에 호출한다. placed는 이번 경우에 플레이어가 놓은 오브젝트다
        public void Begin(MapRoot map, BallController ball, IReadOnlyList<GridObject> placed, int maxCells, float stepDistance, int extraSteps)
        {
            _map = map;
            _grid = map.MapGrid;
            _ball = ball;
            _maxCells = Mathf.Max(1, maxCells);
            // 공이 멈춰 있는 시간(정렬·사망 연출)까지 고려해 이동 칸 수 상한의 두 배를 스텝 상한으로 둔다
            _maxSteps = Mathf.CeilToInt(_maxCells / Mathf.Max(0.001f, stepDistance)) * 2 + extraSteps;

            _firstSeen.Clear();
            _order.Clear();
            _contacted.Clear();
            _placedByCell.Clear();
            _laserChecks.Clear();
            _shifts.Clear();
            _windCells.Clear();
            _winds.Clear();
            _reverseBalls.Clear();
            _projectiles.Clear();
            Steps = 0;
            CellsTravelled = 0f;
            Capped = false;
            _windLanesChecked = false;

            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i] != null) _placedByCell[placed[i].Cell] = placed[i];
            }

            _ballMover.Collider = ball.GetComponent<Collider2D>();
            _ballMover.Body = ball.GetComponent<Rigidbody2D>();
            _ballMover.HasLast = false;

            foreach (ReverseBallController reverse in FindObjectsByType<ReverseBallController>(FindObjectsSortMode.InstanceID))
            {
                var mover = new Mover { Collider = reverse.GetComponent<Collider2D>(), Body = reverse.GetComponent<Rigidbody2D>() };
                if (mover.Collider != null && mover.Body != null) _reverseBalls.Add(mover);
            }

            GridObject[] objects = map.GetComponentsInChildren<GridObject>(true);
            System.Array.Sort(objects, CompareByCell);
            _hasShooters = false;
            foreach (GridObject gridObject in objects)
            {
                if (gridObject is LaserObject laser)
                {
                    PrepareLaser(laser);
                }
                else if (gridObject is ShiftBlockObject shift)
                {
                    PrepareShift(shift);
                }
                else if (gridObject is WindObject wind)
                {
                    _winds.Add(wind);
                    MarkLine(wind.Cell, wind.Direction);
                }
                else if (gridObject is WindCellObject windCell)
                {
                    _windCells.Add(windCell);
                    Vector3Int target = windCell.Cell + (Vector3Int)windCell.Direction;
                    if (_grid.IsInside(target)) Mark(target);
                }
                else if (gridObject is ShootingBlockObject)
                {
                    _hasShooters = true;
                }
            }

            _recording = true;
        }

        // 기록을 멈춘다 (클리어·사망 순간, 또는 상한 도달)
        public void StopRecording()
        {
            _recording = false;
        }

        // 기록 순서에서 칸의 위치를 반환한다 (없으면 -1)
        public int IndexOf(Vector3Int cell)
        {
            return _firstSeen.TryGetValue(cell, out int index) ? index : -1;
        }

        // 공·반사 공에 붙인 ContactProbe가 트리거 접촉을 알린다
        internal void NotifyContact(Collider2D other)
        {
            if (!_recording || other == null) return;
            GridObject gridObject = other.GetComponentInParent<GridObject>();
            if (gridObject != null && gridObject.IsPlacedByPlayer) _contacted.Add(gridObject);
        }

        private void FixedUpdate()
        {
            if (!_recording || _ball == null) return;
            if (!_ball.IsRunning) return;

            Steps++;
            RecordMover(_ballMover, _ball.InteractionDirection, true);
            for (int i = 0; i < _reverseBalls.Count; i++) RecordMover(_reverseBalls[i], Vector2Int.zero, false);
            if (_hasShooters) RecordProjectiles();

            CheckLaserBlocks();
            CheckShiftBlocks();
            CheckWindCells();
            if (!_windLanesChecked)
            {
                // 바람 결은 런 시작(SaveRunState) 때 만들어지므로 첫 스텝에 한 번 본다
                CheckWindLanes();
                _windLanesChecked = true;
            }

            if (CellsTravelled >= _maxCells || Steps >= _maxSteps)
            {
                // 같은 스텝에서 멈춰야 같은 배치의 결과가 매번 같다
                Capped = true;
                _recording = false;
                _ball.SetPaused(true);
            }
        }

        // 이동체 하나의 콜라이더 범위(앞쪽으로 넓힌 범위)에 걸친 칸을 기록한다
        private void RecordMover(Mover mover, Vector2Int knownDirection, bool countTravel)
        {
            if (mover.Collider == null || mover.Body == null || !mover.Collider.enabled || !mover.Collider.gameObject.activeInHierarchy) return;

            Vector2 position = mover.Body.position;
            Vector2 delta = mover.HasLast ? position - mover.LastPosition : Vector2.zero;
            mover.LastPosition = position;
            mover.HasLast = true;

            float moved = delta.magnitude;
            if (countTravel && moved < TeleportThreshold) CellsTravelled += moved;

            Vector2Int direction = knownDirection;
            if (direction == Vector2Int.zero && moved > 0.0001f && moved < TeleportThreshold)
            {
                direction = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                    ? new Vector2Int(delta.x > 0f ? 1 : -1, 0)
                    : new Vector2Int(0, delta.y > 0f ? 1 : -1);
            }

            GetCellRange(mover.Collider.bounds, direction, out Vector3Int min, out Vector3Int max);
            for (int x = min.x; x <= max.x; x++)
            {
                for (int y = min.y; y <= max.y; y++) Mark(new Vector3Int(x, y, 0));
            }
        }

        // 발사체를 찾아 기록하고, 발사체 범위에 들어온 배치 오브젝트를 상호작용으로 센다
        private void RecordProjectiles()
        {
            _projectileScratch.Clear();
            foreach (ProjectileController projectile in FindObjectsByType<ProjectileController>(FindObjectsSortMode.InstanceID))
            {
                Collider2D collider = projectile.GetComponent<Collider2D>();
                if (collider == null) continue;
                if (!_projectiles.TryGetValue(collider, out Mover mover))
                {
                    mover = new Mover { Collider = collider, Body = projectile.GetComponent<Rigidbody2D>() };
                    _projectiles.Add(collider, mover);
                }
                _projectileScratch.Add(collider);
                RecordMover(mover, Vector2Int.zero, false);

                GetCellRange(collider.bounds, Vector2Int.zero, out Vector3Int min, out Vector3Int max);
                for (int x = min.x; x <= max.x; x++)
                {
                    for (int y = min.y; y <= max.y; y++)
                    {
                        if (_placedByCell.TryGetValue(new Vector3Int(x, y, 0), out GridObject placed) && placed != null)
                            _contacted.Add(placed);
                    }
                }
            }
        }

        // 꺼진(발사 중인) 레이저의 빔이 배치 오브젝트에서 끊기면 상호작용으로 센다
        private void CheckLaserBlocks()
        {
            for (int i = 0; i < _laserChecks.Count; i++)
            {
                LaserBlockCheck check = _laserChecks[i];
                if (check.Laser == null || check.Placed == null || check.Laser.IsOn || !check.Placed.BlocksLaser) continue;
                int beams = check.Laser.GetComponentsInChildren<LaserBeam>(false).Length;
                if (beams == check.Distance - 1) _contacted.Add(check.Placed);
            }
        }

        // 시프트 블록이 가려는 칸을 배치 오브젝트가 막고 있으면 상호작용으로 센다
        private void CheckShiftBlocks()
        {
            for (int i = 0; i < _shifts.Count; i++)
            {
                ShiftInfo info = _shifts[i];
                if (info.Shift == null) continue;
                Vector3Int target = info.Shift.IsOn ? info.Away : info.Home;
                if (info.Shift.Cell == target) continue;
                if (_placedByCell.TryGetValue(target, out GridObject placed) && placed != null && placed.IsSolid) _contacted.Add(placed);
            }
        }

        // 공이 바람 칸에 있을 때 밀려날 칸을 배치 오브젝트가 막고 있으면 상호작용으로 센다
        private void CheckWindCells()
        {
            if (_windCells.Count == 0 || _ballMover.Collider == null) return;
            Vector3Int ballCell = _grid.WorldToCell((Vector3)(Vector2)_ballMover.Body.position);
            ballCell.z = 0;
            for (int i = 0; i < _windCells.Count; i++)
            {
                WindCellObject windCell = _windCells[i];
                if (windCell == null || windCell.Cell != ballCell) continue;
                Vector3Int target = windCell.Cell + (Vector3Int)windCell.Direction;
                if (_placedByCell.TryGetValue(target, out GridObject placed) && placed != null && placed.IsSolid) _contacted.Add(placed);
            }
        }

        // 선풍기 바람 결이 배치 오브젝트에서 끊겼으면 상호작용으로 센다
        private void CheckWindLanes()
        {
            for (int i = 0; i < _winds.Count; i++)
            {
                WindObject wind = _winds[i];
                if (wind == null) continue;
                Vector3Int step = (Vector3Int)wind.Direction;
                for (Vector3Int cell = wind.Cell + step; _grid.IsInside(cell); cell += step)
                {
                    if (wind.HasLaneAt(cell)) continue;
                    if (_placedByCell.TryGetValue(cell, out GridObject placed) && placed != null && placed.IsSolid) _contacted.Add(placed);
                    break;
                }
            }
        }

        // 레이저 빔이 지날 수 있는 칸을 미리 기록하고, 그 줄에 놓인 단단한 배치 오브젝트를 검사 대상으로 둔다
        private void PrepareLaser(LaserObject laser)
        {
            Vector2Int direction = laser.direction;
            MarkLine(laser.Cell, direction);
            foreach (KeyValuePair<Vector3Int, GridObject> pair in _placedByCell)
            {
                Vector3Int offset = pair.Key - laser.Cell;
                if (direction.x != 0 && offset.y != 0) continue;
                if (direction.y != 0 && offset.x != 0) continue;
                int distance = offset.x * direction.x + offset.y * direction.y;
                if (distance > 0) _laserChecks.Add(new LaserBlockCheck { Laser = laser, Placed = pair.Value, Distance = distance });
            }
        }

        // 시프트 블록의 두 자리(원래 칸, 옮겨 갈 칸)를 미리 기록한다
        private void PrepareShift(ShiftBlockObject shift)
        {
            // 런 시작 직전에는 RestoreRunState로 원래 상태다. 켜진 채 시작하는 블록은 지금 칸이 옮겨 간 칸이다
            Vector3Int offset = (Vector3Int)shift._direction;
            Vector3Int home = shift.IsOn ? shift.Cell - offset : shift.Cell;
            var info = new ShiftInfo { Shift = shift, Home = home, Away = home + offset };
            _shifts.Add(info);
            if (_grid.IsInside(info.Home)) Mark(info.Home);
            if (_grid.IsInside(info.Away)) Mark(info.Away);
        }

        // 시작 칸 다음 칸부터 맵 끝까지 한 줄을 기록한다
        private void MarkLine(Vector3Int origin, Vector2Int direction)
        {
            if (direction == Vector2Int.zero) return;
            Vector3Int step = (Vector3Int)direction;
            for (Vector3Int cell = origin + step; _grid.IsInside(cell); cell += step) Mark(cell);
        }

        // 처음 본 칸이면 순서에 추가한다
        private void Mark(Vector3Int cell)
        {
            cell.z = 0;
            if (_firstSeen.ContainsKey(cell)) return;
            _firstSeen.Add(cell, _order.Count);
            _order.Add(cell);
        }

        // 콜라이더 범위를 옆으로는 살짝 줄이고 이동 방향 앞쪽으로는 넓혀 칸 범위로 바꾼다
        private void GetCellRange(Bounds bounds, Vector2Int direction, out Vector3Int min, out Vector3Int max)
        {
            Vector3 low = bounds.min + new Vector3(SideShrink, SideShrink, 0f);
            Vector3 high = bounds.max - new Vector3(SideShrink, SideShrink, 0f);
            if (direction.x > 0) high.x += ForwardMargin;
            else if (direction.x < 0) low.x -= ForwardMargin;
            else if (direction.y > 0) high.y += ForwardMargin;
            else if (direction.y < 0) low.y -= ForwardMargin;

            min = _grid.WorldToCell(new Vector3(low.x, low.y, 0f));
            max = _grid.WorldToCell(new Vector3(high.x, high.y, 0f));
            if (max.x < min.x) (min.x, max.x) = (max.x, min.x);
            if (max.y < min.y) (min.y, max.y) = (max.y, min.y);
        }

        private static int CompareByCell(GridObject a, GridObject b)
        {
            int compare = a.Cell.x.CompareTo(b.Cell.x);
            return compare != 0 ? compare : a.Cell.y.CompareTo(b.Cell.y);
        }
    }
}
#endif
