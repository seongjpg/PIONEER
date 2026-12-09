// 역할: FixedUpdate 스텝 단위 시뮬레이터. 배치 하나와 출발 방향으로 런을 실행해 결과(클리어·사망·미종료), 별, 배치 오브젝트 상호작용,
//       그리고 "어느 칸(또는 신호·연결 채널)을 몇 번째 스텝에 처음 읽었는지"를 돌려준다. 탐색기는 이 기록으로 다음 배치 후보를 고른다.
//       "읽기"는 그 칸에 무엇이 있느냐에 따라 결과가 달라질 수 있는 모든 조회다 (공·발사체의 접촉 검사 범위, GetObjectAt, 레이저 빔 줄,
//       바람 결 만들기, 포탈 짝 찾기, 시프트 이동 검사, 기록기의 상호작용 검사). 넉넉하게 기록하면 런 수만 늘고 정답은 빠지지 않는다.
// 의존: SimModel
// 비고: Unity API를 쓰지 않는다. 각 동작은 지금 게임 스크립트를 그대로 옮겼다.
//   - BallController: 스텝 이동, 접촉 시 정렬 대기 스텝, 스냅 후 상태·이동 변경, 벽 복귀 반사, 포탈·파이프, 일시 이동(바람), 사망 연출 스텝
//   - 각 GridObject의 IsSolid·CreateMovement·ApplyState·ReceiveSignal, ShiftBlockObject.ResolveSwitchMoves, TransportObject.TryGetExit
//   - LaserObject.RefreshBeam(매 스텝), WindObject.BuildLanes(런 시작), Trigger 해제, ProjectileController(캐스트 접촉)
//   - RunTraceRecorder의 상호작용 판정·이동 칸 수·스텝 상한
//   한 스텝 순서: 기록기(-3000) → 공 FixedUpdate → 레이저 FixedUpdate → 발사체 FixedUpdate → 물리(공 트리거 Exit → Enter).
//   같은 실행 순서 값을 가진 스크립트끼리의 순서와, 한 스텝에 동시에 생긴 트리거 Enter의 순서는 Unity가 보장하지 않는다.
//   그런 동시 Enter가 있으면 SimultaneousEnters로 센다.
using System;
using System.Collections.Generic;

namespace Pioneer.Validation.Sim
{
    // 배치 입력 하나
    public struct SimPlacementInput
    {
        public int PlaceableIndex;
        public int X;
        public int Y;
    }

    // 런 결과
    public sealed class SimRunResult
    {
        public string Outcome;
        public int Stars;
        public float CellsTravelled;
        public bool EndedByLoop;
        public int SimultaneousEnters;
        public bool[] Interacted = new bool[0];
        public bool AllInteracted;
    }

    // FixedUpdate 스텝 시뮬레이터
    public sealed class SimEngine
    {
        public const int Never = int.MaxValue;

        private const float TeleportThreshold = 0.9f;  // RunTraceRecorder: 한 스텝에 이만큼 넘게 움직이면 순간 이동
        private const float RecorderSideShrink = 0.02f;
        private const int DomainMargin = 3;

        // ── 내부 자료형 ──────────────────────────────────────────────────

        // 이동 방식 (Id로 같은 객체인지 구분한다. 0은 없음)
        private struct Mv
        {
            public int Dx, Dy;
            public bool Temp;
            public int Cells;
            public int Id;
        }

        // 이동을 바꾸는 대상: 오브젝트 또는 선풍기 바람 결
        private struct Changer
        {
            public byte Type;   // 0 없음, 1 오브젝트, 2 바람 결
            public int Id;      // 오브젝트 번호 (바람 결이면 선풍기 번호)
            public int Sub;     // 바람 결 칸 번호 (1부터)
        }

        // 콜라이더 식별 (Gen이 바뀌면 다른 콜라이더로 본다: 다시 켜짐·이동)
        private struct Cid : IEquatable<Cid>
        {
            public byte Type;   // 0 오브젝트 콜라이더, 1 레이저 빔, 2 바람 결
            public int Owner;
            public int Sub;
            public int Gen;

            public bool Equals(Cid other) => Type == other.Type && Owner == other.Owner && Sub == other.Sub && Gen == other.Gen;
            public override bool Equals(object obj) => obj is Cid other && Equals(other);
            public override int GetHashCode() => (Type * 397) ^ (Owner * 7919) ^ (Sub * 104729) ^ Gen;
            public bool SameIgnoringGen(Cid other) => Type == other.Type && Owner == other.Owner && Sub == other.Sub;
        }

        // 지금 위치의 콜라이더 하나
        private struct Col
        {
            public Cid Id;
            public SimShape Shape;
            public float X, Y;  // 모양 기준점 (오프셋 적용 전)
            public long Rank;
        }

        // 런 중 오브젝트 상태
        private sealed class Obj
        {
            public int Id;
            public SimObjectDef Def;
            public SimKind Kind;
            public int X, Y;
            public bool Active;
            public int ParentId, ContentId;
            public int PlacementIndex;   // 플레이어가 놓은 루트 오브젝트면 배치 번호, 아니면 -1
            public bool On, Slash, Broken, Collected, HasHome;
            public int Hits, ActiveSides, HomeX, HomeY;
            public sbyte Prepared;       // 시프트 _preparedMove: -1 없음, 0 false, 1 true
            public int ActiveGen, MoveGen, GateGen;
            // 레이저
            public int BeamCount;
            public int[] BeamGen = new int[0];
            public int ScanVersion = -1;
            public bool ScanOn, ScanActive;
            // 선풍기
            public int LaneCount;

            public bool IsOpen => (Def.RequiredSides & 15) != 0 && (ActiveSides & Def.RequiredSides & 15) == (Def.RequiredSides & 15);
        }

        // 발사체
        private sealed class Proj
        {
            public float X, Y;
            public Mv Move;
            public bool HasBefore;
            public Mv Before;
            public float WindEndX, WindEndY;
            public int OwnerId;
            public float Radius, OffX, OffY, Speed;
            public int BornStep;
            public bool Consumed;
            public readonly List<Cid> Handled = new List<Cid>();
        }

        // 시프트 이동 요청 (ShiftBlockObject.MoveRequest)
        private sealed class MoveRequest
        {
            public Obj Shift;
            public int TX, TY;
            public int State;  // 0 Pending, 1 Visiting, 2 Allowed, 3 Blocked
            public int NextOccupant;
        }

        private struct Occupant
        {
            public int X, Y;
            public MoveRequest Request;
        }

        private struct LaserCheck
        {
            public int LaserId;
            public int Placement;
            public int Distance;
        }

        private struct ShiftInfo
        {
            public int ShiftId;
            public int HomeX, HomeY, AwayX, AwayY;
        }

        // ── 맵 고정 정보 ─────────────────────────────────────────────────

        private readonly SimMap _map;
        private readonly float _step;
        private readonly float _skin;
        private readonly int _dMinX, _dMinY, _dW, _dH;
        private readonly int _cellKeyCount;
        private readonly Dictionary<int, int> _switchKeys = new Dictionary<int, int>();
        private readonly Dictionary<long, int> _channelKeys = new Dictionary<long, int>();
        private readonly int _keyCount;
        private readonly float _objReachX, _objReachY;     // 오브젝트 콜라이더가 칸 중앙에서 뻗는 최대 거리 (맵+배치 원형)
        private readonly float _placeReachX, _placeReachY; // 배치 원형 콜라이더가 칸 중앙에서 뻗는 최대 거리
        private readonly float _ballReachX, _ballReachY;
        private readonly bool[] _placeableMask;

        // ── 런 상태 ──────────────────────────────────────────────────────

        private readonly List<Obj> _objs = new List<Obj>();
        private readonly List<Obj> _pool = new List<Obj>();
        private List<int>[] _cellObjs;
        private readonly List<int> _lasers = new List<int>();
        private readonly List<int> _winds = new List<int>();
        private readonly List<int> _windCells = new List<int>();
        private readonly List<int> _transports = new List<int>();
        private readonly List<Proj> _projs = new List<Proj>();
        private readonly List<Col> _colScratch = new List<Col>();
        private readonly List<Cid> _overlaps = new List<Cid>();
        private readonly List<Col> _newOverlaps = new List<Col>();
        private readonly List<Mv> _suspended = new List<Mv>();
        private readonly HashSet<ulong> _seenStates = new HashSet<ulong>();

        // 읽기 기록 (칸·키별 처음 읽은 스텝)
        private readonly int[] _readStamp;
        private readonly int[] _readStep;
        private int _runStamp;

        // 배치
        private SimPlacementInput[] _placements = new SimPlacementInput[0];
        private int _placementCount;
        private readonly int[] _placedStamp;
        private readonly int[] _placedAt;
        private bool[] _contacted = new bool[0];
        private int[] _placedRootId = new int[0];

        // 공
        private float _px, _py;
        private Mv _cur;
        private Changer _pendMC;
        private int _pendSC;          // 상태를 바꾸는 오브젝트 번호 (-1 없음)
        private bool _hasPending;
        private bool _pendTransport;
        private float _snapX, _snapY;
        private int _align;
        private int _wallReturn = -1;
        private int _transportExit = -1;
        private float _tempEndX, _tempEndY;
        private int _tempSteps;
        private bool _running, _dying, _paused;
        private int _deathSteps;
        private int _stars;
        private int _material;
        private int _mvCounter;
        private string _end;
        private bool _endByLoop;
        private int _simultaneous;

        // 기록기
        private bool _recording;
        private int _recSteps;
        private float _travelled;
        private bool _hasLast;
        private float _lastX, _lastY;
        private int _maxCells;
        private int _maxSteps;
        private bool _laneChecked;
        private readonly List<LaserCheck> _laserChecks = new List<LaserCheck>();
        private readonly List<ShiftInfo> _shiftInfos = new List<ShiftInfo>();

        private int _stepIndex;
        private int _solidVersion;
        private int _genCounter;

        public SimEngine(SimMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _step = map.BallCellsPerSecond * map.FixedDeltaTime;
            _skin = map.ContactSkin;

            int minX = Math.Min(map.MinX, map.TileMinX) - DomainMargin;
            int minY = Math.Min(map.MinY, map.TileMinY) - DomainMargin;
            int maxX = Math.Max(map.MaxX, map.TileMaxX) + DomainMargin;
            int maxY = Math.Max(map.MaxY, map.TileMaxY) + DomainMargin;
            _dMinX = minX;
            _dMinY = minY;
            _dW = Math.Max(1, maxX - minX);
            _dH = Math.Max(1, maxY - minY);
            _cellKeyCount = _dW * _dH;

            int key = _cellKeyCount;
            foreach (SimObjectDef def in AllDefs())
            {
                if (def.Kind == SimKind.Switch || def.Kind == SimKind.Shift)
                {
                    if (!_switchKeys.ContainsKey(def.Index)) _switchKeys[def.Index] = key++;
                }
                if (def.Kind == SimKind.Portal || def.Kind == SimKind.Pipe)
                {
                    long channel = ChannelId(def.Kind, def.Index);
                    if (!_channelKeys.ContainsKey(channel)) _channelKeys[channel] = key++;
                }
            }
            _keyCount = key;
            _readStamp = new int[_keyCount];
            _readStep = new int[_keyCount];
            _placedStamp = new int[_cellKeyCount];
            _placedAt = new int[_cellKeyCount];
            _cellObjs = new List<int>[_cellKeyCount];

            _placeableMask = new bool[_cellKeyCount];
            for (int i = 0; i + 1 < map.PlaceableCells.Count; i += 2)
            {
                int index = CellIndex(map.PlaceableCells[i], map.PlaceableCells[i + 1]);
                if (index >= 0) _placeableMask[index] = true;
            }

            MeasureReach(map.Objects, ref _objReachX, ref _objReachY);
            MeasureReach(map.Templates, ref _objReachX, ref _objReachY);
            MeasureReach(map.Templates, ref _placeReachX, ref _placeReachY);
            ShapeReach(map.BallShape, out _ballReachX, out _ballReachY);
        }

        public SimMap Map => _map;
        public int KeyCount => _keyCount;

        // ── 키 (탐색기용) ────────────────────────────────────────────────

        public int CellIndex(int x, int y)
        {
            int cx = x - _dMinX;
            int cy = y - _dMinY;
            if (cx < 0 || cy < 0 || cx >= _dW || cy >= _dH) return -1;
            return cx + cy * _dW;
        }

        public int SwitchKey(int index) => _switchKeys.TryGetValue(index, out int key) ? key : -1;

        public int ChannelKey(SimKind kind, int index) => _channelKeys.TryGetValue(ChannelId(kind, index), out int key) ? key : -1;

        // 칸·키를 이번 런에서 처음 읽은 스텝 (읽지 않았으면 Never)
        public int FirstRead(int key)
        {
            if (key < 0 || key >= _keyCount || _readStamp[key] != _runStamp) return Never;
            return _readStep[key];
        }

        // 이번 런의 키별 처음 읽은 스텝을 복사한다 (탐색기가 깊이마다 보관)
        public void CopyFirstReads(int[] destination)
        {
            for (int key = 0; key < _keyCount; key++) destination[key] = _readStamp[key] == _runStamp ? _readStep[key] : Never;
        }

        public bool IsInsideMap(int x, int y) => x >= _map.MinX && x < _map.MaxX && y >= _map.MinY && y < _map.MaxY;

        public bool IsInsideTiles(int x, int y) => x >= _map.TileMinX && x < _map.TileMaxX && y >= _map.TileMinY && y < _map.TileMaxY;

        public bool IsPlaceable(int x, int y)
        {
            int index = CellIndex(x, y);
            return index >= 0 && _placeableMask[index];
        }

        private static long ChannelId(SimKind kind, int index) => ((long)kind << 32) ^ (uint)index;

        private IEnumerable<SimObjectDef> AllDefs()
        {
            foreach (SimObjectDef def in _map.Objects) yield return def;
            foreach (SimObjectDef def in _map.Templates) yield return def;
        }

        private static void MeasureReach(List<SimObjectDef> defs, ref float reachX, ref float reachY)
        {
            foreach (SimObjectDef def in defs)
            {
                foreach (SimShape shape in def.Shapes)
                {
                    ShapeReach(shape, out float x, out float y);
                    reachX = Math.Max(reachX, x);
                    reachY = Math.Max(reachY, y);
                }
            }
        }

        private static void ShapeReach(SimShape shape, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            if (shape == null) return;
            if (shape.Type == SimShapeType.Box)
            {
                x = Math.Abs(shape.CX) + shape.HX + shape.R;
                y = Math.Abs(shape.CY) + shape.HY + shape.R;
            }
            else if (shape.Type == SimShapeType.Circle)
            {
                x = Math.Abs(shape.CX) + shape.R;
                y = Math.Abs(shape.CY) + shape.R;
            }
        }

        // ── 런 ───────────────────────────────────────────────────────────

        // 출발 방향(0 아래, 1 왼쪽, 2 위, 3 오른쪽)과 배치로 런을 실행한다
        public SimRunResult Run(int direction, IReadOnlyList<SimPlacementInput> placements, int maxCells)
        {
            Begin(direction, placements, maxCells);
            while (_end == null) Step();

            var result = new SimRunResult
            {
                Outcome = _end,
                Stars = _stars,
                CellsTravelled = _travelled,
                EndedByLoop = _endByLoop,
                SimultaneousEnters = _simultaneous,
                Interacted = new bool[_placementCount],
            };
            bool all = true;
            for (int i = 0; i < _placementCount; i++)
            {
                result.Interacted[i] = _contacted[i];
                all &= _contacted[i];
            }
            result.AllInteracted = all;
            return result;
        }

        private void Begin(int direction, IReadOnlyList<SimPlacementInput> placements, int maxCells)
        {
            _runStamp++;
            if (_runStamp == int.MaxValue)
            {
                Array.Clear(_readStamp, 0, _readStamp.Length);
                Array.Clear(_placedStamp, 0, _placedStamp.Length);
                _runStamp = 1;
            }
            _stepIndex = 0;
            _solidVersion = 0;
            _genCounter = 0;
            _mvCounter = 0;
            _end = null;
            _endByLoop = false;
            _simultaneous = 0;
            _seenStates.Clear();
            _projs.Clear();
            _overlaps.Clear();
            _suspended.Clear();

            _placementCount = placements.Count;
            if (_placements.Length < _placementCount) _placements = new SimPlacementInput[_placementCount];
            for (int i = 0; i < _placementCount; i++) _placements[i] = placements[i];
            if (_contacted.Length < _placementCount) _contacted = new bool[_placementCount];
            Array.Clear(_contacted, 0, _contacted.Length);
            if (_placedRootId.Length < _placementCount) _placedRootId = new int[_placementCount];

            BuildObjects();

            // 기록기 준비 (RunTraceRecorder.Begin)
            _maxCells = Math.Max(1, maxCells);
            _maxSteps = (int)Math.Ceiling(_maxCells / Math.Max(0.001f, _step)) * 2 + _map.DeathSteps + 50;
            _recSteps = 0;
            _travelled = 0f;
            _hasLast = false;
            _laneChecked = false;
            PrepareRecorderChecks();

            // 편집 상태에서 이미 갱신된 빔과, 공이 스폰에서 이미 닿아 있던 콜라이더 (Enter가 생기지 않음)
            _px = CenterX(_map.SpawnX);
            _py = CenterY(_map.SpawnY);
            foreach (int id in _lasers) RefreshBeam(_objs[id], true);
            CollectBallOverlaps(_newOverlaps);
            for (int i = 0; i < _newOverlaps.Count; i++) _overlaps.Add(_newOverlaps[i].Id);

            // RunState.Enter: MapRoot.SaveRunState (선풍기는 바람 결을 만든다) → BallController.Launch
            for (int i = 0; i < _objs.Count; i++)
            {
                if (_objs[i].Kind == SimKind.Wind) BuildLanes(_objs[i]);
            }
            _stars = 0;
            _material = 0;
            ClearMotionState();
            _cur = NewMove(SimDirections.X[direction & 3], SimDirections.Y[direction & 3], false, 0);
            _running = true;
            _dying = false;
            _paused = false;
            _recording = true;
        }

        // 맵 오브젝트(등록 순서) → 배치 루트 → 배치 내부 오브젝트 순서로 만든다
        private void BuildObjects()
        {
            _objs.Clear();
            _lasers.Clear();
            _winds.Clear();
            _windCells.Clear();
            _transports.Clear();
            for (int i = 0; i < _cellObjs.Length; i++) _cellObjs[i]?.Clear();

            for (int i = 0; i < _map.Objects.Count; i++)
            {
                SimObjectDef def = _map.Objects[i];
                AddObj(def, def.X, def.Y, -1, def.ParentIndex, def.ContentIndex);
            }

            var contents = new List<(int Root, int Template)>();
            for (int p = 0; p < _placementCount; p++)
            {
                SimPlaceable placeable = _map.Placeables[_placements[p].PlaceableIndex];
                SimObjectDef def = _map.Templates[placeable.TemplateIndex];
                Obj root = AddObj(def, _placements[p].X, _placements[p].Y, p, -1, -1);
                _placedRootId[p] = root.Id;
                if (def.ContentIndex >= 0) contents.Add((root.Id, def.ContentIndex));
            }
            foreach ((int rootId, int templateIndex) in contents)
            {
                Obj root = _objs[rootId];
                SimObjectDef def = _map.Templates[templateIndex];
                Obj content = AddObj(def, root.X, root.Y, -1, rootId, -1);
                root.ContentId = content.Id;
            }

            for (int i = 0; i < _objs.Count; i++)
            {
                Obj obj = _objs[i];
                switch (obj.Kind)
                {
                    case SimKind.Laser: _lasers.Add(i); break;
                    case SimKind.Wind: _winds.Add(i); break;
                    case SimKind.WindCell: _windCells.Add(i); break;
                    case SimKind.Portal:
                    case SimKind.Pipe: _transports.Add(i); break;
                }
            }
        }

        private Obj AddObj(SimObjectDef def, int x, int y, int placementIndex, int parentId, int contentId)
        {
            int id = _objs.Count;
            Obj obj;
            if (id < _pool.Count) obj = _pool[id];
            else
            {
                obj = new Obj();
                _pool.Add(obj);
            }
            obj.Id = id;
            obj.Def = def;
            obj.Kind = def.Kind;
            obj.X = x;
            obj.Y = y;
            obj.Active = def.Active;
            obj.ParentId = parentId;
            obj.ContentId = contentId;
            obj.PlacementIndex = placementIndex;
            obj.On = def.On;
            obj.Slash = def.Slash;
            obj.Broken = def.Broken;
            obj.Collected = def.Collected;
            obj.Hits = def.Hits;
            obj.ActiveSides = def.ActiveSides;
            obj.HasHome = def.HasHome;
            obj.HomeX = def.HomeX;
            obj.HomeY = def.HomeY;
            obj.Prepared = -1;
            obj.ActiveGen = 0;
            obj.MoveGen = 0;
            obj.GateGen = 0;
            obj.BeamCount = 0;
            obj.ScanVersion = -1;
            obj.LaneCount = 0;
            _objs.Add(obj);
            IndexAdd(obj);
            return obj;
        }

        private void IndexAdd(Obj obj)
        {
            int index = CellIndex(obj.X, obj.Y);
            if (index < 0) return;
            List<int> list = _cellObjs[index] ?? (_cellObjs[index] = new List<int>(2));
            int at = list.Count;
            while (at > 0 && list[at - 1] > obj.Id) at--;
            list.Insert(at, obj.Id);
        }

        private void IndexRemove(Obj obj)
        {
            int index = CellIndex(obj.X, obj.Y);
            if (index < 0) return;
            _cellObjs[index]?.Remove(obj.Id);
        }

        // 한 FixedUpdate 스텝
        private void Step()
        {
            _stepIndex++;

            // RunTraceRecorder.FixedUpdate (실행 순서 -3000)
            if (_recording && _running)
            {
                _recSteps++;
                RecordBallTravel();
                RecordProjectiles();
                CheckLaserBlocks();
                CheckShiftBlocks();
                CheckWindCells();
                if (!_laneChecked)
                {
                    CheckWindLanes();
                    _laneChecked = true;
                }
                if (_travelled >= _maxCells || _recSteps >= _maxSteps)
                {
                    // 같은 스텝에서 공을 멈춘다 → MapRunExecutor는 미종료로 끝낸다
                    _recording = false;
                    _paused = true;
                    _end = SimOutcome.Timeout;
                    return;
                }
            }

            BallFixedUpdate();
            if (_end != null) return;

            for (int i = 0; i < _lasers.Count; i++)
            {
                Obj laser = _objs[_lasers[i]];
                if (laser.Active) RefreshBeam(laser, false);
            }

            for (int i = 0; i < _projs.Count; i++)
            {
                Proj proj = _projs[i];
                if (proj.Consumed || proj.BornStep == _stepIndex) continue;
                ProjectileFixedUpdate(proj);
                if (_end != null) return;
            }

            PhysicsBall();
            if (_end != null) return;

            Housekeeping();
        }

        // 발사체 정리, 맵 밖 이탈, 사망 연출 생략
        private void Housekeeping()
        {
            for (int i = _projs.Count - 1; i >= 0; i--)
            {
                Proj proj = _projs[i];
                // 맵 밖으로 나간 발사체는 다시 돌아오지 못한다 (방향을 바꾸는 콜라이더가 모두 맵 안에 있다)
                if (proj.Consumed || !InsideDomain(proj.X, proj.Y)) _projs.RemoveAt(i);
            }

            if (_dying && _projs.Count == 0)
            {
                // 남은 사망 연출 동안 결과를 바꿀 수 있는 것이 없다
                _end = SimOutcome.Died;
                return;
            }

            if (_running && !_dying && _projs.Count == 0 && !InsideDomain(_px, _py))
            {
                _end = SimOutcome.Timeout;
                _endByLoop = true;
            }
        }

        private bool InsideDomain(float x, float y)
        {
            int cx = WorldToCellX(x);
            int cy = WorldToCellY(y);
            return cx >= _dMinX && cy >= _dMinY && cx < _dMinX + _dW && cy < _dMinY + _dH;
        }

        // ── 좌표 ─────────────────────────────────────────────────────────

        private float CenterX(int cell) => _map.OriginX + (cell + 0.5f) * _map.CellSizeX;
        private float CenterY(int cell) => _map.OriginY + (cell + 0.5f) * _map.CellSizeY;
        private int WorldToCellX(float x) => (int)Math.Floor((x - _map.OriginX) / _map.CellSizeX);
        private int WorldToCellY(float y) => (int)Math.Floor((y - _map.OriginY) / _map.CellSizeY);

        // ── 읽기 기록 ────────────────────────────────────────────────────

        private void MarkKey(int key)
        {
            if (key < 0 || key >= _keyCount || _readStamp[key] == _runStamp) return;
            _readStamp[key] = _runStamp;
            _readStep[key] = _stepIndex;
        }

        private void MarkCell(int x, int y)
        {
            MarkKey(CellIndex(x, y));
        }

        // 월드 사각형 안에 배치 오브젝트 콜라이더가 닿을 수 있는 칸을 모두 읽은 것으로 기록한다
        // 칸 중앙 ± (배치 원형 콜라이더 최대 범위)가 사각형과 접촉 여유 거리 안으로 겹치는 칸만 기록한다.
        // (칸 경계로 내림해 범위를 잡으면 공이 절대 닿을 수 없는 옆줄·대각선 칸까지 기록돼 후보가 크게 늘어난다)
        private void MarkRegion(float minX, float minY, float maxX, float maxY)
        {
            float padX = _placeReachX + _skin + 0.0005f;
            float padY = _placeReachY + _skin + 0.0005f;
            int x0 = WorldToCellX(minX - padX) - 1;
            int x1 = WorldToCellX(maxX + padX) + 1;
            int y0 = WorldToCellY(minY - padY) - 1;
            int y1 = WorldToCellY(maxY + padY) + 1;
            for (int y = y0; y <= y1; y++)
            {
                float cy = CenterY(y);
                if (cy - padY >= maxY || cy + padY <= minY) continue;
                for (int x = x0; x <= x1; x++)
                {
                    float cx = CenterX(x);
                    if (cx - padX >= maxX || cx + padX <= minX) continue;
                    MarkCell(x, y);
                }
            }
        }

        // ── 오브젝트 조회 ────────────────────────────────────────────────

        // MapRoot.GetObjectAt: 등록 순서로 처음 찾은 오브젝트 (비활성 포함)
        private Obj GetObjectAt(int x, int y)
        {
            MarkCell(x, y);
            int index = CellIndex(x, y);
            if (index < 0) return null;
            List<int> list = _cellObjs[index];
            return list == null || list.Count == 0 ? null : _objs[list[0]];
        }

        // 활성 오브젝트 중 막는 것이 있는지 (Map.GetComponentsInChildren<GridObject>() 기준)
        private bool ActiveLaserBlockerAt(int x, int y)
        {
            MarkCell(x, y);
            int index = CellIndex(x, y);
            if (index < 0) return false;
            List<int> list = _cellObjs[index];
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                Obj obj = _objs[list[i]];
                if (obj.Active && BlocksLaser(obj)) return true;
            }
            return false;
        }

        private static bool BlocksLaser(Obj obj) =>
            obj.Kind == SimKind.Rotate90 || obj.Kind == SimKind.RotateReflector || IsSolid(obj);

        private static bool IsSolid(Obj obj)
        {
            switch (obj.Kind)
            {
                case SimKind.Wall:
                case SimKind.Pipe:
                case SimKind.Laser:
                case SimKind.Shift:
                case SimKind.Wind:
                case SimKind.Shooter:
                    return true;
                case SimKind.Toggle:
                    return !obj.On;
                case SimKind.Breakable:
                    return !obj.Broken;
                default:
                    return false;
            }
        }

        private bool IsChangerSolid(Changer changer)
        {
            return changer.Type == 1 && IsSolid(_objs[changer.Id]);
        }

        // ── 콜라이더 ─────────────────────────────────────────────────────

        private bool ShapeEnabled(Obj obj, SimShape shape)
        {
            if (!obj.Active || shape.Type == SimShapeType.None) return false;
            if (shape.Gate == SimGate.Always) return true;
            switch (obj.Kind)
            {
                case SimKind.Star: return !obj.Collected;
                case SimKind.Breakable: return !obj.Broken;
                case SimKind.Toggle: return !obj.On;
                case SimKind.Trigger: return !obj.IsOpen;
                default: return true;
            }
        }

        private static int ShapeGen(Obj obj, SimShape shape)
        {
            int gen = obj.ActiveGen * 1000003 + obj.MoveGen * 1009;
            if (shape.Gate == SimGate.State) gen += obj.GateGen;
            return gen;
        }

        // 월드 사각형 근처의 켜진 콜라이더를 모은다 (오브젝트 → 빔 → 바람 결 순서)
        private void CollectColliders(float minX, float minY, float maxX, float maxY, List<Col> output)
        {
            output.Clear();
            int x0 = WorldToCellX(minX - _objReachX - _skin) - 1;
            int x1 = WorldToCellX(maxX + _objReachX + _skin) + 1;
            int y0 = WorldToCellY(minY - _objReachY - _skin) - 1;
            int y1 = WorldToCellY(maxY + _objReachY + _skin) + 1;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int index = CellIndex(x, y);
                    if (index < 0) continue;
                    List<int> list = _cellObjs[index];
                    if (list == null) continue;
                    for (int n = 0; n < list.Count; n++)
                    {
                        Obj obj = _objs[list[n]];
                        List<SimShape> shapes = obj.Def.Shapes;
                        for (int s = 0; s < shapes.Count; s++)
                        {
                            SimShape shape = shapes[s];
                            if (!ShapeEnabled(obj, shape)) continue;
                            output.Add(new Col
                            {
                                Id = new Cid { Type = 0, Owner = obj.Id, Sub = s, Gen = ShapeGen(obj, shape) },
                                Shape = shape,
                                X = CenterX(obj.X),
                                Y = CenterY(obj.Y),
                                Rank = ((long)obj.Id << 8) | (long)s,
                            });
                        }
                    }
                }
            }

            for (int i = 0; i < _lasers.Count; i++)
            {
                Obj laser = _objs[_lasers[i]];
                if (!laser.Active || laser.BeamCount <= 0) continue;
                CollectLine(laser, laser.Def.BeamStepX, laser.Def.BeamStepY, laser.BeamCount, laser.Def.BeamShape, 1, minX, minY, maxX, maxY, output);
            }
            for (int i = 0; i < _winds.Count; i++)
            {
                Obj wind = _objs[_winds[i]];
                if (!wind.Active || wind.LaneCount <= 0) continue;
                float stepX = wind.Def.DirX * _map.CellSizeX;
                float stepY = wind.Def.DirY * _map.CellSizeY;
                CollectLine(wind, stepX, stepY, wind.LaneCount, wind.Def.LaneShape, 2, minX, minY, maxX, maxY, output);
            }
        }

        // 한 줄로 늘어선 빔·바람 결 중 사각형 근처 것만 모은다
        private void CollectLine(Obj owner, float stepX, float stepY, int count, SimShape shape, byte type,
            float minX, float minY, float maxX, float maxY, List<Col> output)
        {
            if (shape.Type == SimShapeType.None) return;
            float ox = CenterX(owner.X);
            float oy = CenterY(owner.Y);
            ShapeReach(shape, out float rx, out float ry);
            rx += _skin + 0.01f;
            ry += _skin + 0.01f;
            for (int k = 1; k <= count; k++)
            {
                float cx = type == 2 ? CenterX(owner.X + owner.Def.DirX * k) : ox + stepX * k;
                float cy = type == 2 ? CenterY(owner.Y + owner.Def.DirY * k) : oy + stepY * k;
                if (cx + rx < minX || cx - rx > maxX || cy + ry < minY || cy - ry > maxY) continue;
                int gen = type == 1 && k - 1 < owner.BeamGen.Length ? owner.BeamGen[k - 1] : owner.ActiveGen;
                output.Add(new Col
                {
                    Id = new Cid { Type = type, Owner = owner.Id, Sub = k, Gen = gen },
                    Shape = shape,
                    X = cx,
                    Y = cy,
                    Rank = ((long)type << 40) | ((long)owner.Id << 16) | (long)k,
                });
            }
        }

        // 두 모양이 겹치는지 (ContactSkin 거리 안이면 겹친 것으로 본다)
        private bool Overlap(SimShape a, float ax, float ay, SimShape b, float bx, float by)
        {
            ax += a.CX;
            ay += a.CY;
            bx += b.CX;
            by += b.CY;
            if (a.Type == SimShapeType.Circle && b.Type == SimShapeType.Circle)
            {
                float dx = ax - bx;
                float dy = ay - by;
                float rr = a.R + b.R + _skin;
                return dx * dx + dy * dy < rr * rr;
            }
            if (a.Type == SimShapeType.Circle && b.Type == SimShapeType.Box) return CircleBox(ax, ay, a.R, bx, by, b);
            if (a.Type == SimShapeType.Box && b.Type == SimShapeType.Circle) return CircleBox(bx, by, b.R, ax, ay, a);
            if (a.Type == SimShapeType.Box && b.Type == SimShapeType.Box)
            {
                float pad = a.R + b.R + _skin;
                return Math.Abs(ax - bx) < a.HX + b.HX + pad && Math.Abs(ay - by) < a.HY + b.HY + pad;
            }
            return false;
        }

        private bool CircleBox(float cx, float cy, float r, float bx, float by, SimShape box)
        {
            float qx = Math.Max(bx - box.HX, Math.Min(cx, bx + box.HX));
            float qy = Math.Max(by - box.HY, Math.Min(cy, by + box.HY));
            float dx = cx - qx;
            float dy = cy - qy;
            float rr = r + box.R + _skin;
            return dx * dx + dy * dy < rr * rr;
        }

        private readonly SimShape _castMover = new SimShape { Type = SimShapeType.Circle };

        // 원(발사체)을 축 방향으로 움직일 때 모양에 처음 닿는 거리. 시작부터 겹치면 0, 닿지 않으면 -1
        private float CastCircle(float px, float py, float radius, int dx, int dy, float maxDistance, SimShape shape, float sx, float sy)
        {
            _castMover.R = radius;
            if (Overlap(_castMover, px, py, shape, sx, sy)) return 0f;
            sx += shape.CX;
            sy += shape.CY;
            float along = dx != 0 ? (sx - px) * dx : (sy - py) * dy;
            float side = dx != 0 ? py - sy : px - sx;
            float halfAlong = dx != 0 ? shape.HX : shape.HY;
            float halfSide = dx != 0 ? shape.HY : shape.HX;
            float rr = radius + shape.R + _skin;
            float reach;
            if (shape.Type == SimShapeType.Box)
            {
                float offset = Math.Abs(side);
                if (offset < halfSide) reach = halfAlong + rr;
                else if (offset < halfSide + rr)
                {
                    float d = offset - halfSide;
                    reach = halfAlong + (float)Math.Sqrt(rr * rr - d * d);
                }
                else return -1f;
            }
            else if (shape.Type == SimShapeType.Circle)
            {
                if (Math.Abs(side) >= rr) return -1f;
                reach = (float)Math.Sqrt(rr * rr - side * side);
            }
            else return -1f;
            float distance = along - reach;
            if (distance < 0f || distance > maxDistance) return -1f;
            return distance;
        }

        // ── 공 (BallController) ──────────────────────────────────────────

        private Mv NewMove(int dx, int dy, bool temp, int cells)
        {
            return new Mv { Dx = dx, Dy = dy, Temp = temp, Cells = cells, Id = ++_mvCounter };
        }

        private bool HasTimedTemporary => _cur.Id != 0 && _cur.Temp && _cur.Cells > 0;

        private void BallFixedUpdate()
        {
            if (!_running || _paused) return;

            if (_dying)
            {
                _deathSteps--;
                if (_deathSteps <= 0)
                {
                    // FinishDeath → Died → InGameManager.Stop
                    _dying = false;
                    _running = false;
                    _end = SimOutcome.Died;
                }
                return;
            }

            if (_hasPending && _align <= 0)
            {
                ApplyPendingChange();
                if (_end != null || !_running || _dying) return;
            }

            if (HasTimedTemporary && _tempSteps <= 0)
            {
                Teleport(_tempEndX, _tempEndY);
                _tempSteps = 0;
                PopTemporaryMovement();
            }

            if (_cur.Id == 0) return;

            float deltaX = _cur.Dx * _step;
            float deltaY = _cur.Dy * _step;
            _px = _px + deltaX;
            _py = _py + deltaY;
            if (_hasPending) _align--;
            if (HasTimedTemporary) _tempSteps--;
        }

        private void Teleport(float x, float y)
        {
            _px = x;
            _py = y;
        }

        private void ApplyMovement(Mv next)
        {
            if (next.Id == 0 || next.Id == _cur.Id) return;
            if (next.Temp) PushTemporaryMovement(next);
            else _cur = next;
        }

        private void PushTemporaryMovement(Mv next)
        {
            _suspended.Add(_cur);
            _cur = next;
            if (next.Cells <= 0) return;
            _tempEndX = _px + next.Dx * (float)next.Cells;
            _tempEndY = _py + next.Dy * (float)next.Cells;
            _tempSteps = (int)Math.Floor(next.Cells / _step);
        }

        private void PopTemporaryMovement()
        {
            if (_suspended.Count == 0) return;
            _cur = _suspended[_suspended.Count - 1];
            _suspended.RemoveAt(_suspended.Count - 1);
        }

        private int CalculateAlignSteps(float snapX, float snapY)
        {
            float toX = snapX - _px;
            float toY = snapY - _py;
            float distance = toX * _cur.Dx + toY * _cur.Dy;
            return distance <= 0f ? 0 : (int)Math.Floor(distance / _step);
        }

        // 막는 오브젝트면 앞 칸 중앙, 아니면 그 칸 중앙
        private void GetSnapPosition(int targetX, int targetY, bool isSolid, out float x, out float y)
        {
            if (isSolid)
            {
                targetX -= _cur.Dx;
                targetY -= _cur.Dy;
            }
            x = CenterX(targetX);
            y = CenterY(targetY);
        }

        private void ClearPending()
        {
            _pendTransport = false;
            _pendMC = default;
            _pendSC = -1;
            _hasPending = false;
            _align = 0;
        }

        private void ClearMotionState()
        {
            ClearPending();
            _wallReturn = -1;
            _transportExit = -1;
            _suspended.Clear();
            _cur = default;
            _tempSteps = 0;
        }

        // 트리거 Enter (BallController.OnTriggerEnter2D). 대기를 새로 정했으면 true
        private bool BallOnEnter(Col col)
        {
            if (!_running || _dying || _cur.Id == 0) return false;

            Changer changer;
            Obj transport = null;
            if (col.Id.Type == 0)
            {
                if (!col.Shape.OnSelf) return false;
                Obj owner = _objs[col.Id.Owner];
                if (owner.Kind == SimKind.Portal || owner.Kind == SimKind.Pipe)
                {
                    transport = owner;
                    if (owner.Id == _transportExit) return false;
                }
                changer = new Changer { Type = 1, Id = owner.Id };
            }
            else if (col.Id.Type == 2)
            {
                changer = new Changer { Type = 2, Id = col.Id.Owner, Sub = col.Id.Sub };
            }
            else
            {
                return false; // 레이저 빔에는 IBallMovementChanger가 없다
            }

            if (changer.Type == 1 && changer.Id == _wallReturn) return false;

            _pendMC = changer;
            _pendSC = changer.Type == 1 ? changer.Id : -1;
            _hasPending = true;
            _pendTransport = transport != null && TryGetExit(transport, _cur.Dx, _cur.Dy, out _, out _, out _);
            bool isSolid = transport != null ? !_pendTransport : IsChangerSolid(changer);

            int targetX, targetY;
            if (changer.Type == 1)
            {
                targetX = _objs[changer.Id].X;
                targetY = _objs[changer.Id].Y;
            }
            else
            {
                Obj wind = _objs[changer.Id];
                targetX = wind.X + wind.Def.DirX * changer.Sub;
                targetY = wind.Y + wind.Def.DirY * changer.Sub;
            }
            GetSnapPosition(targetX, targetY, isSolid, out _snapX, out _snapY);
            _align = CalculateAlignSteps(_snapX, _snapY);
            return true;
        }

        private void BallOnExit(Cid id)
        {
            if (id.Type != 0) return;
            Obj owner = _objs[id.Owner];
            SimShape shape = owner.Def.Shapes[id.Sub];
            if (!shape.OnSelf) return;
            if (_wallReturn == owner.Id) _wallReturn = -1;
            if (_transportExit == owner.Id) _transportExit = -1;
        }

        // 정렬이 끝나면 스냅 후 상태 변경, 이동 변경 순서로 적용한다
        private void ApplyPendingChange()
        {
            Changer changer = _pendMC;
            int stateChanger = _pendSC;
            bool shouldTransport = _pendTransport;
            ClearPending();

            if (changer.Type == 1)
            {
                Obj target = _objs[changer.Id];
                if (target.Kind == SimKind.Portal || target.Kind == SimKind.Pipe)
                {
                    ApplyTransport(target, shouldTransport);
                    CheckRepeat();
                    return;
                }
            }

            Teleport(_snapX, _snapY);
            bool wasSolid = changer.Type != 0 && IsChangerSolid(changer);
            int inX = _cur.Dx;
            int inY = _cur.Dy;
            if (stateChanger >= 0) ApplyState(_objs[stateChanger]);
            if (_end != null || !_running || _dying) return;

            if (changer.Type != 0) ApplyContactMovement(changer);
            if (wasSolid && _cur.Dx == -inX && _cur.Dy == -inY && changer.Type == 1) ApplyWallReturnReflection();
            CheckRepeat();
        }

        private void ApplyWallReturnReflection()
        {
            Obj reflector = GetObjectAt(WorldToCellX(_px), WorldToCellY(_py));
            if (reflector == null || (reflector.Kind != SimKind.Rotate90 && reflector.Kind != SimKind.RotateReflector)) return;
            _wallReturn = reflector.Id;
            ApplyContactMovement(new Changer { Type = 1, Id = reflector.Id });
        }

        private void ApplyContactMovement(Changer changer)
        {
            ApplyMovement(CreateMovement(changer, _cur, true));
        }

        private void ApplyTransport(Obj entrance, bool shouldTransport)
        {
            int inX = _cur.Dx;
            int inY = _cur.Dy;
            if (entrance.Kind == SimKind.Pipe && !AllowsEntry(entrance, inX, inY))
            {
                TryKill();
                return;
            }

            if (!shouldTransport || !TryGetExit(entrance, inX, inY, out Obj exit, out int dirX, out int dirY))
            {
                GetSnapPosition(entrance.X, entrance.Y, true, out float backX, out float backY);
                Teleport(backX, backY);
                ReplaceWithTransportDirection(-inX, -inY);
                return;
            }

            float destX = CenterX(exit.X);
            float destY = CenterY(exit.Y);
            _transportExit = exit.Id;
            Teleport(destX, destY);
            if (entrance.Kind == SimKind.Pipe) ReplaceWithTransportDirection(dirX, dirY);
            else if (HasTimedTemporary)
            {
                _tempEndX += destX - _snapX;
                _tempEndY += destY - _snapY;
            }
        }

        private void ReplaceWithTransportDirection(int dx, int dy)
        {
            _suspended.Clear();
            _tempSteps = 0;
            ApplyMovement(NewMove(dx, dy, false, 0));
        }

        private void TryKill()
        {
            if (!_running || _dying || _paused) return;
            Kill();
        }

        // BallModel.Kill → BallController.HandleDied (+ 기록기 정지)
        private void Kill()
        {
            _dying = true;
            _deathSteps = _map.DeathSteps;
            ClearPending();
            _recording = false;
        }

        // BallModel.CollectStar와 같은 맵별 목표를 사용한다.
        private void CollectStar()
        {
            int required = Math.Max(1, _map.RequiredStarCount);
            if (_stars >= required) return;
            _stars++;
            if (_stars >= required)
            {
                _running = false;
                ClearPending();
                _recording = false;
                _end = SimOutcome.Clear;
            }
        }

        // ── 오브젝트 동작 ────────────────────────────────────────────────

        // IBallStateChanger.ApplyState
        private void ApplyState(Obj obj)
        {
            switch (obj.Kind)
            {
                case SimKind.Border:
                    Kill();
                    break;
                case SimKind.Star:
                    TryCollect(obj);
                    break;
                case SimKind.Switch:
                    SwitchApplyState(obj);
                    break;
                case SimKind.Forge:
                    _material = obj.Def.Material;
                    break;
                case SimKind.Breakable:
                    if (obj.Broken || _material != 1) return;
                    SetBroken(obj);
                    break;
            }
        }

        private bool TryCollect(Obj star)
        {
            if (star.Collected) return false;
            star.Collected = true;
            star.GateGen++;
            CollectStar();
            return true;
        }

        private void SetBroken(Obj wall)
        {
            wall.Broken = true;
            wall.GateGen++;
            _solidVersion++;
        }

        // IBallMovementChanger.CreateMovement. forBall이면 발사 블록이 발사체를 만든다
        private Mv CreateMovement(Changer changer, Mv current, bool forBall)
        {
            if (changer.Type == 2) return LaneCreateMovement(_objs[changer.Id], changer.Sub, current);
            Obj obj = _objs[changer.Id];
            switch (obj.Kind)
            {
                case SimKind.Wall:
                case SimKind.Laser:
                case SimKind.Shift:
                    return NewMove(-current.Dx, -current.Dy, false, 0);
                case SimKind.Toggle:
                    return IsSolid(obj) ? NewMove(-current.Dx, -current.Dy, false, 0) : current;
                case SimKind.Rotate90:
                    return Reflect(current.Dx, current.Dy, obj.Slash);
                case SimKind.RotateReflector:
                    {
                        Mv reflected = Reflect(current.Dx, current.Dy, obj.Slash);
                        obj.Slash = !obj.Slash;
                        return reflected;
                    }
                case SimKind.Breakable:
                    if (obj.Broken) return current;
                    obj.Hits++;
                    if (obj.Hits >= obj.Def.MaxHits) SetBroken(obj);
                    return NewMove(-current.Dx, -current.Dy, false, 0);
                case SimKind.WindCell:
                    return WindCellCanPush(obj, current) ? NewMove(obj.Def.DirX, obj.Def.DirY, true, 1) : current;
                case SimKind.Shooter:
                    if (forBall) SpawnProjectile(obj, current.Dx, current.Dy);
                    return NewMove(-current.Dx, -current.Dy, false, 0);
                default:
                    return current;
            }
        }

        private Mv Reflect(int dx, int dy, bool slash)
        {
            int rx = dy;
            int ry = dx;
            return slash ? NewMove(rx, ry, false, 0) : NewMove(-rx, -ry, false, 0);
        }

        private bool WindCellCanPush(Obj cell, Mv current)
        {
            bool parallel = (current.Dx == cell.Def.DirX && current.Dy == cell.Def.DirY) ||
                            (current.Dx == -cell.Def.DirX && current.Dy == -cell.Def.DirY);
            if (parallel || current.Temp) return false;
            int tx = cell.X + cell.Def.DirX;
            int ty = cell.Y + cell.Def.DirY;
            MarkCell(tx, ty);
            bool canPush = false;
            if (IsInsideMap(tx, ty))
            {
                Obj obstacle = GetObjectAt(tx, ty);
                canPush = obstacle == null || !IsSolid(obstacle);
            }
            return canPush;
        }

        private Mv LaneCreateMovement(Obj wind, int sub, Mv current)
        {
            int wx = wind.Def.DirX;
            int wy = wind.Def.DirY;
            bool parallel = (current.Dx == wx && current.Dy == wy) || (current.Dx == -wx && current.Dy == -wy);
            if (parallel || current.Temp) return current;
            // HasLaneAt(이 칸 + 바람 방향) = 다음 칸도 이 선풍기의 결인지
            if (sub + 1 > wind.LaneCount) return current;
            return NewMove(wx, wy, true, 1);
        }

        // WindObject.BuildLanes (런 시작)
        private void BuildLanes(Obj wind)
        {
            int count = 0;
            int x = wind.X + wind.Def.DirX;
            int y = wind.Y + wind.Def.DirY;
            if (wind.Def.DirX == 0 && wind.Def.DirY == 0)
            {
                wind.LaneCount = 0;
                return;
            }
            while (IsInsideMap(x, y))
            {
                Obj obstacle = GetObjectAt(x, y);
                if (obstacle != null && IsSolid(obstacle)) break;
                count++;
                x += wind.Def.DirX;
                y += wind.Def.DirY;
            }
            wind.LaneCount = count;
        }

        // ── 스위치·신호 ──────────────────────────────────────────────────

        private void SwitchApplyState(Obj sw)
        {
            sw.On = !sw.On;
            ResolveSwitchMoves(sw);
            // MapRoot.BroadcastSignal: 등록 순서, 보낸 오브젝트 제외
            for (int i = 0; i < _objs.Count; i++)
            {
                Obj obj = _objs[i];
                if (obj == sw) continue;
                ReceiveSignal(obj, sw);
            }
        }

        private void ReceiveSignal(Obj obj, Obj sw)
        {
            switch (obj.Kind)
            {
                case SimKind.Laser:
                    if (obj.Def.Index != sw.Def.Index) return;
                    obj.On = sw.On;
                    RefreshBeam(obj, true);
                    break;
                case SimKind.Toggle:
                    if (obj.Def.Index != sw.Def.Index) return;
                    if (obj.On != sw.On)
                    {
                        obj.On = sw.On;
                        obj.GateGen++;
                        _solidVersion++;
                    }
                    break;
                case SimKind.Shift:
                    if (obj.Def.Index != sw.Def.Index) return;
                    sbyte prepared = obj.Prepared;
                    obj.Prepared = -1;
                    ShiftApplySwitchState(obj, sw.On, prepared);
                    break;
            }
        }

        private void GetShiftTarget(Obj shift, bool isOn, out int x, out int y)
        {
            if (!shift.HasHome)
            {
                shift.HomeX = shift.X;
                shift.HomeY = shift.Y;
                shift.HasHome = true;
            }
            x = isOn ? shift.HomeX + shift.Def.DirX : shift.HomeX;
            y = isOn ? shift.HomeY + shift.Def.DirY : shift.HomeY;
        }

        private void ShiftApplySwitchState(Obj shift, bool isOn, sbyte prepared)
        {
            GetShiftTarget(shift, isOn, out int tx, out int ty);
            shift.On = isOn;
            if (shift.X == tx && shift.Y == ty) return;
            if (prepared == 0) return;
            if (prepared < 0)
            {
                MarkCell(tx, ty);
                int index = CellIndex(tx, ty);
                List<int> list = index >= 0 ? _cellObjs[index] : null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        Obj other = _objs[list[i]];
                        if (other != shift && other.Active && IsSolid(other)) return;
                    }
                }
            }
            MoveToCell(shift, tx, ty);
        }

        private void MoveToCell(Obj obj, int x, int y)
        {
            IndexRemove(obj);
            obj.X = x;
            obj.Y = y;
            obj.MoveGen++;
            IndexAdd(obj);
            _solidVersion++;
        }

        private readonly List<MoveRequest> _requests = new List<MoveRequest>();
        private readonly List<Occupant> _occupants = new List<Occupant>();
        private readonly List<MoveRequest> _path = new List<MoveRequest>();
        private readonly List<MoveRequest> _moveOrder = new List<MoveRequest>();

        // ShiftBlockObject.ResolveSwitchMoves
        private void ResolveSwitchMoves(Obj source)
        {
            MarkKey(SwitchKey(source.Def.Index));
            bool isOn = source.On;
            _requests.Clear();
            _occupants.Clear();
            for (int i = 0; i < _objs.Count; i++)
            {
                Obj obj = _objs[i];
                MoveRequest request = null;
                if (obj.Kind == SimKind.Shift && obj.Def.Index == source.Def.Index)
                {
                    obj.Prepared = 0;
                    GetShiftTarget(obj, isOn, out int tx, out int ty);
                    if (tx != obj.X || ty != obj.Y)
                    {
                        request = new MoveRequest { Shift = obj, TX = tx, TY = ty };
                        _requests.Add(request);
                    }
                }
                bool isSolid = obj.Kind == SimKind.Toggle && obj.Def.Index == source.Def.Index ? !isOn : IsSolid(obj);
                if (isSolid) _occupants.Add(new Occupant { X = obj.X, Y = obj.Y, Request = request });
            }

            _requests.Sort((a, b) => CompareCells(a.TX, a.TY, b.TX, b.TY));
            _occupants.Sort((a, b) => CompareCells(a.X, a.Y, b.X, b.Y));
            for (int i = 0; i < _requests.Count; i++)
            {
                MoveRequest request = _requests[i];
                MarkCell(request.TX, request.TY);
                bool duplicate = (i > 0 && _requests[i - 1].TX == request.TX && _requests[i - 1].TY == request.TY) ||
                                 (i + 1 < _requests.Count && _requests[i + 1].TX == request.TX && _requests[i + 1].TY == request.TY);
                if (duplicate)
                {
                    request.State = 3;
                    continue;
                }
                request.NextOccupant = LowerBound(request.TX, request.TY);
            }

            _moveOrder.Clear();
            foreach (MoveRequest request in _requests)
            {
                if (request.State != 0) continue;
                request.State = 1;
                _path.Clear();
                _path.Add(request);
                while (_path.Count > 0)
                {
                    MoveRequest current = _path[_path.Count - 1];
                    int index = current.NextOccupant;
                    if (index == _occupants.Count || _occupants[index].X != current.TX || _occupants[index].Y != current.TY)
                    {
                        current.State = 2;
                        _moveOrder.Add(current);
                        _path.RemoveAt(_path.Count - 1);
                        continue;
                    }

                    MoveRequest dependency = _occupants[index].Request;
                    if (dependency == null || dependency.State == 3 || dependency.State == 1)
                    {
                        foreach (MoveRequest blocked in _path) blocked.State = 3;
                        _path.Clear();
                        break;
                    }

                    current.NextOccupant++;
                    if (dependency.State == 2) continue;
                    dependency.State = 1;
                    _path.Add(dependency);
                }
            }

            foreach (MoveRequest request in _moveOrder)
            {
                MoveToCell(request.Shift, request.TX, request.TY);
                request.Shift.Prepared = 1;
            }
        }

        private static int CompareCells(int ax, int ay, int bx, int by)
        {
            int compare = ax.CompareTo(bx);
            return compare != 0 ? compare : ay.CompareTo(by);
        }

        private int LowerBound(int x, int y)
        {
            int start = 0;
            int end = _occupants.Count;
            while (start < end)
            {
                int mid = start + (end - start) / 2;
                if (CompareCells(_occupants[mid].X, _occupants[mid].Y, x, y) < 0) start = mid + 1;
                else end = mid;
            }
            return start;
        }

        // ── 포탈·파이프 (TransportObject) ────────────────────────────────

        private static bool AllowsEntry(Obj transport, int inX, int inY)
        {
            if (transport.Kind != SimKind.Pipe) return true;
            return inX == -transport.Def.DirX && inY == -transport.Def.DirY;
        }

        private bool TryGetExit(Obj entrance, int inX, int inY, out Obj exit, out int dirX, out int dirY)
        {
            exit = null;
            dirX = inX;
            dirY = inY;
            if (!AllowsEntry(entrance, inX, inY)) return false;
            bool found = TryGetExitCore(entrance, inX, inY, ref dirX, ref dirY, out exit);
            return found;
        }

        private bool TryGetExitCore(Obj entrance, int inX, int inY, ref int dirX, ref int dirY, out Obj exit)
        {
            exit = null;
            MarkKey(ChannelKey(entrance.Kind, entrance.Def.Index));

            Obj partner = null;
            for (int i = 0; i < _transports.Count; i++)
            {
                Obj candidate = _objs[_transports[i]];
                if (candidate == entrance || !candidate.Active || candidate.Kind != entrance.Kind || candidate.Def.Index != entrance.Def.Index) continue;
                if (partner != null) return false;
                partner = candidate;
            }
            if (partner == null) return false;

            if (partner.Kind == SimKind.Pipe)
            {
                dirX = partner.Def.DirX;
                dirY = partner.Def.DirY;
            }
            int nx = partner.X + dirX;
            int ny = partner.Y + dirY;
            MarkCell(nx, ny);
            if (!IsInsideMap(nx, ny)) return false;
            Obj next = GetObjectAt(nx, ny);
            if (next != null && IsSolid(next)) return false;
            exit = partner;
            return true;
        }

        // ── 트리거 ───────────────────────────────────────────────────────

        private void RegisterEntry(Obj trigger, int dx, int dy)
        {
            if (trigger.IsOpen) return;
            int entry = 0;
            if (dx == 1 && dy == 0) entry = 1;        // 오른쪽으로 이동 → 왼쪽 면
            else if (dx == -1 && dy == 0) entry = 2;  // 왼쪽으로 이동 → 오른쪽 면
            else if (dx == 0 && dy == -1) entry = 4;  // 아래로 이동 → 위 면
            else if (dx == 0 && dy == 1) entry = 8;   // 위로 이동 → 아래 면
            int next = trigger.ActiveSides | (entry & trigger.Def.RequiredSides & 15);
            if (next == trigger.ActiveSides) return;
            trigger.ActiveSides = next;
            if (!trigger.IsOpen) return;

            // 해제: 자기 콜라이더를 끄고 내부 오브젝트를 켠다
            trigger.GateGen++;
            if (trigger.ContentId >= 0)
            {
                Obj content = _objs[trigger.ContentId];
                if (!content.Active)
                {
                    content.Active = true;
                    content.ActiveGen++;
                    content.ScanVersion = -1;
                }
            }
            _solidVersion++;
        }

        // ── 레이저 ───────────────────────────────────────────────────────

        // LaserObject.RefreshBeam. 막는 오브젝트 배치가 바뀌지 않았으면 같은 결과라 다시 계산하지 않는다
        private void RefreshBeam(Obj laser, bool force)
        {
            if (!force && laser.ScanVersion == _solidVersion && laser.ScanOn == laser.On && laser.ScanActive == laser.Active) return;
            laser.ScanVersion = _solidVersion;
            laser.ScanOn = laser.On;
            laser.ScanActive = laser.Active;

            int freeCells = 0;
            if (!laser.On && laser.Active)
            {
                int dx = laser.Def.DirX;
                int dy = laser.Def.DirY;
                if (Math.Abs(dx) + Math.Abs(dy) == 1)
                {
                    if (dx > 0) freeCells = _map.MaxX - laser.X - 1;
                    else if (dx < 0) freeCells = laser.X - _map.MinX;
                    else if (dy > 0) freeCells = _map.MaxY - laser.Y - 1;
                    else freeCells = laser.Y - _map.MinY;

                    for (int k = 1; k <= freeCells; k++)
                    {
                        if (ActiveLaserBlockerAt(laser.X + dx * k, laser.Y + dy * k))
                        {
                            freeCells = k - 1;
                            break;
                        }
                    }
                }
                if (freeCells < 0) freeCells = 0;
            }

            if (laser.BeamGen.Length < freeCells) Array.Resize(ref laser.BeamGen, Math.Max(freeCells, laser.BeamGen.Length * 2));
            while (laser.BeamCount < freeCells) laser.BeamGen[laser.BeamCount++] = ++_genCounter;
            if (laser.BeamCount > freeCells) laser.BeamCount = freeCells;
        }

        // ── 발사체 (ProjectileController) ────────────────────────────────

        private void SpawnProjectile(Obj shooter, int dx, int dy)
        {
            SimObjectDef def = shooter.Def;
            if (!def.HasProjectile) return;
            float extent = dx != 0 ? def.ShooterExtentX : def.ShooterExtentY;
            float distance = extent + def.ProjectileSpawnRadius + 0.05f;
            var proj = new Proj
            {
                X = CenterX(shooter.X) + def.ShooterCenterX + dx * distance,
                Y = CenterY(shooter.Y) + def.ShooterCenterY + dy * distance,
                Move = NewMove(dx, dy, false, 0),
                OwnerId = shooter.Id,
                Radius = def.ProjectileRadius,
                OffX = def.ProjectileOffsetX,
                OffY = def.ProjectileOffsetY,
                Speed = def.ProjectileSpeed,
                BornStep = _stepIndex,
            };
            _projs.Add(proj);
        }

        private readonly List<Col> _castCols = new List<Col>();
        private readonly List<(float Distance, Col Col)> _hits = new List<(float, Col)>();

        private void ProjectileFixedUpdate(Proj proj)
        {
            if (!_running)
            {
                proj.Consumed = true;
                return;
            }

            float px = proj.X;
            float py = proj.Y;
            if (proj.HasBefore)
            {
                float ex = px - proj.WindEndX;
                float ey = py - proj.WindEndY;
                if (ex * ex + ey * ey < 0.000001f)
                {
                    proj.Move = proj.Before;
                    proj.HasBefore = false;
                }
            }

            int dx = proj.Move.Dx;
            int dy = proj.Move.Dy;
            float distance = proj.Speed * _map.FixedDeltaTime;
            if (proj.HasBefore)
            {
                float ex = px - proj.WindEndX;
                float ey = py - proj.WindEndY;
                distance = Math.Min(distance, (float)Math.Sqrt(ex * ex + ey * ey));
            }

            float cx = px + proj.OffX;
            float cy = py + proj.OffY;
            float endX = cx + dx * distance;
            float endY = cy + dy * distance;
            float minX = Math.Min(cx, endX) - proj.Radius;
            float maxX = Math.Max(cx, endX) + proj.Radius;
            float minY = Math.Min(cy, endY) - proj.Radius;
            float maxY = Math.Max(cy, endY) + proj.Radius;
            MarkRegion(minX, minY, maxX, maxY);
            CollectColliders(minX, minY, maxX, maxY, _castCols);

            // 떨어진 콜라이더는 처리 기록에서 뺀다
            _castMover.R = proj.Radius;
            SimShape circle = _castMover;
            for (int i = proj.Handled.Count - 1; i >= 0; i--)
            {
                Cid handled = proj.Handled[i];
                bool still = false;
                for (int c = 0; c < _castCols.Count; c++)
                {
                    if (!_castCols[c].Id.Equals(handled)) continue;
                    still = Overlap(circle, cx, cy, _castCols[c].Shape, _castCols[c].X, _castCols[c].Y);
                    break;
                }
                if (!still) proj.Handled.RemoveAt(i);
            }

            _hits.Clear();
            for (int c = 0; c < _castCols.Count; c++)
            {
                Col col = _castCols[c];
                float hit = CastCircle(cx, cy, proj.Radius, dx, dy, distance, col.Shape, col.X, col.Y);
                if (hit >= 0f) _hits.Add((hit, col));
            }
            _hits.Sort((a, b) =>
            {
                int compare = a.Distance.CompareTo(b.Distance);
                return compare != 0 ? compare : a.Col.Rank.CompareTo(b.Col.Rank);
            });

            for (int i = 0; i < _hits.Count; i++)
            {
                if (ProjectileHandleContact(proj, _hits[i].Col, _hits[i].Distance)) return;
                if (_end != null) return;
            }

            proj.X = px + dx * distance;
            proj.Y = py + dy * distance;
        }

        private bool ContainsHandled(Proj proj, Cid id)
        {
            for (int i = 0; i < proj.Handled.Count; i++)
            {
                if (proj.Handled[i].Equals(id)) return true;
            }
            return false;
        }

        private bool ProjectileHandleContact(Proj proj, Col col, float hitDistance)
        {
            if (ContainsHandled(proj, col.Id)) return false;

            if (col.Id.Type == 1)
            {
                proj.Consumed = true;
                return true;
            }
            if (col.Id.Type == 2)
            {
                proj.Handled.Add(col.Id);
                Obj wind = _objs[col.Id.Owner];
                Mv next = LaneCreateMovement(wind, col.Id.Sub, proj.Move);
                return ProjectileApplyMovement(proj, next, wind.X + wind.Def.DirX * col.Id.Sub, wind.Y + wind.Def.DirY * col.Id.Sub, col.Id);
            }

            Obj target = _objs[col.Id.Owner];
            if (target.Id == proj.OwnerId) return false;
            switch (target.Kind)
            {
                case SimKind.Trigger:
                    if (target.IsOpen) return false;
                    proj.Handled.Add(col.Id);
                    RegisterEntry(target, proj.Move.Dx, proj.Move.Dy);
                    if (!target.IsOpen) return false;
                    proj.X += proj.Move.Dx * hitDistance;
                    proj.Y += proj.Move.Dy * hitDistance;
                    return true;
                case SimKind.Star:
                    if (!TryCollect(target)) return false;
                    break;
                case SimKind.Breakable:
                    CreateMovement(new Changer { Type = 1, Id = target.Id }, proj.Move, false);
                    break;
                case SimKind.Switch:
                    SwitchApplyState(target);
                    break;
                case SimKind.Wall:
                case SimKind.Border:
                case SimKind.Shift:
                    break;
                case SimKind.Toggle:
                    if (!IsSolid(target)) return false;
                    break;
                case SimKind.Portal:
                case SimKind.Pipe:
                    return ProjectileApplyTransport(proj, target, col.Id);
                case SimKind.WindCell:
                    {
                        proj.Handled.Add(col.Id);
                        Mv next = CreateMovement(new Changer { Type = 1, Id = target.Id }, proj.Move, false);
                        return ProjectileApplyMovement(proj, next, target.X, target.Y, col.Id);
                    }
                case SimKind.Rotate90:
                case SimKind.RotateReflector:
                    {
                        Mv next = CreateMovement(new Changer { Type = 1, Id = target.Id }, proj.Move, false);
                        return ProjectileApplyMovement(proj, next, target.X, target.Y, col.Id);
                    }
                default:
                    if (!IsSolid(target)) return false;
                    return ProjectileReflect(proj, target.X, target.Y, col.Id);
            }
            proj.Consumed = true;
            return true;
        }

        private bool ProjectileApplyMovement(Proj proj, Mv next, int cellX, int cellY, Cid contact)
        {
            if (next.Id == proj.Move.Id) return false;
            proj.Handled.Add(contact);
            proj.X = CenterX(cellX);
            proj.Y = CenterY(cellY);
            proj.HasBefore = next.Temp;
            if (next.Temp)
            {
                proj.Before = proj.Move;
                proj.WindEndX = CenterX(cellX + next.Dx * next.Cells);
                proj.WindEndY = CenterY(cellY + next.Dy * next.Cells);
            }
            proj.Move = next;
            return true;
        }

        private bool ProjectileReflect(Proj proj, int cellX, int cellY, Cid contact)
        {
            int inX = proj.Move.Dx;
            int inY = proj.Move.Dy;
            return ProjectileApplyMovement(proj, NewMove(-inX, -inY, false, 0), cellX - inX, cellY - inY, contact);
        }

        private bool ProjectileApplyTransport(Proj proj, Obj entrance, Cid contact)
        {
            if (!TryGetExit(entrance, proj.Move.Dx, proj.Move.Dy, out Obj exit, out int dirX, out int dirY))
            {
                if (entrance.Kind != SimKind.Pipe) return ProjectileReflect(proj, entrance.X, entrance.Y, contact);
                proj.Consumed = true;
                return true;
            }

            float destX = CenterX(exit.X);
            float destY = CenterY(exit.Y);
            proj.X = destX;
            proj.Y = destY;
            // exit.TryGetComponent(out Collider2D): 출구 GameObject의 첫 콜라이더
            for (int s = 0; s < exit.Def.Shapes.Count; s++)
            {
                SimShape shape = exit.Def.Shapes[s];
                if (!shape.OnSelf) continue;
                proj.Handled.Add(new Cid { Type = 0, Owner = exit.Id, Sub = s, Gen = ShapeGen(exit, shape) });
                break;
            }
            if (entrance.Kind == SimKind.Pipe)
            {
                proj.Move = NewMove(dirX, dirY, false, 0);
                proj.HasBefore = false;
            }
            else if (proj.HasBefore)
            {
                proj.WindEndX += destX - CenterX(entrance.X);
                proj.WindEndY += destY - CenterY(entrance.Y);
            }
            return true;
        }

        // ── 물리: 공 트리거 Enter·Exit ───────────────────────────────────

        private void CollectBallOverlaps(List<Col> output)
        {
            SimShape ball = _map.BallShape;
            float bx = _px + ball.CX;
            float by = _py + ball.CY;
            MarkRegion(bx - _ballReachX, by - _ballReachY, bx + _ballReachX, by + _ballReachY);
            CollectColliders(bx - _ballReachX, by - _ballReachY, bx + _ballReachX, by + _ballReachY, _colScratch);
            output.Clear();
            for (int i = 0; i < _colScratch.Count; i++)
            {
                Col col = _colScratch[i];
                if (col.Shape.BallIgnores) continue;
                if (!_map.BallIsTrigger && !col.Shape.IsTrigger) continue;
                if (Overlap(ball, _px, _py, col.Shape, col.X, col.Y)) output.Add(col);
            }
            output.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        }

        private readonly List<Cid> _exitScratch = new List<Cid>();
        private readonly List<Col> _enterScratch = new List<Col>();

        private void PhysicsBall()
        {
            CollectBallOverlaps(_newOverlaps);

            _exitScratch.Clear();
            for (int i = 0; i < _overlaps.Count; i++)
            {
                bool still = false;
                for (int n = 0; n < _newOverlaps.Count; n++)
                {
                    if (_newOverlaps[n].Id.Equals(_overlaps[i]))
                    {
                        still = true;
                        break;
                    }
                }
                if (!still) _exitScratch.Add(_overlaps[i]);
            }
            _enterScratch.Clear();
            for (int n = 0; n < _newOverlaps.Count; n++)
            {
                bool had = false;
                for (int i = 0; i < _overlaps.Count; i++)
                {
                    if (_overlaps[i].Equals(_newOverlaps[n].Id))
                    {
                        had = true;
                        break;
                    }
                }
                if (!had) _enterScratch.Add(_newOverlaps[n]);
            }

            _overlaps.Clear();
            for (int n = 0; n < _newOverlaps.Count; n++) _overlaps.Add(_newOverlaps[n].Id);

            for (int i = 0; i < _exitScratch.Count; i++) BallOnExit(_exitScratch[i]);

            int pendingSet = 0;
            for (int i = 0; i < _enterScratch.Count; i++)
            {
                Col col = _enterScratch[i];
                if (BallOnEnter(col)) pendingSet++;
                RecordContact(col);
                TargetOnEnter(col);
                if (_end != null) return;
            }
            if (pendingSet > 1) _simultaneous++;
        }

        // 맞은편 스크립트의 OnTriggerEnter2D (Trigger 진입면, LaserBeam 사망)
        private void TargetOnEnter(Col col)
        {
            if (col.Id.Type == 1)
            {
                if (_objs[col.Id.Owner].Def.BeamKills) TryKill();
                return;
            }
            if (col.Id.Type != 0) return;
            Obj owner = _objs[col.Id.Owner];
            if (owner.Kind != SimKind.Trigger || !col.Shape.OnSelf || !owner.Active || owner.IsOpen) return;
            if (_cur.Id == 0 || (_cur.Dx == 0 && _cur.Dy == 0)) return;
            RegisterEntry(owner, _cur.Dx, _cur.Dy);
        }

        // ── 기록기 (RunTraceRecorder) ────────────────────────────────────

        private void PrepareRecorderChecks()
        {
            for (int p = 0; p < _placementCount; p++)
            {
                int index = CellIndex(_placements[p].X, _placements[p].Y);
                if (index < 0) continue;
                _placedStamp[index] = _runStamp;
                _placedAt[index] = p;
            }

            _laserChecks.Clear();
            _shiftInfos.Clear();
            for (int i = 0; i < _objs.Count; i++)
            {
                Obj obj = _objs[i];
                if (obj.Kind == SimKind.Laser)
                {
                    int dx = obj.Def.DirX;
                    int dy = obj.Def.DirY;
                    for (int p = 0; p < _placementCount; p++)
                    {
                        int ox = _placements[p].X - obj.X;
                        int oy = _placements[p].Y - obj.Y;
                        if (dx != 0 && oy != 0) continue;
                        if (dy != 0 && ox != 0) continue;
                        int distance = ox * dx + oy * dy;
                        if (distance > 0) _laserChecks.Add(new LaserCheck { LaserId = obj.Id, Placement = p, Distance = distance });
                    }
                }
                else if (obj.Kind == SimKind.Shift)
                {
                    int homeX = obj.On ? obj.X - obj.Def.DirX : obj.X;
                    int homeY = obj.On ? obj.Y - obj.Def.DirY : obj.Y;
                    _shiftInfos.Add(new ShiftInfo { ShiftId = obj.Id, HomeX = homeX, HomeY = homeY, AwayX = homeX + obj.Def.DirX, AwayY = homeY + obj.Def.DirY });
                }
            }
        }

        private int PlacementAt(int x, int y)
        {
            int index = CellIndex(x, y);
            if (index < 0 || _placedStamp[index] != _runStamp) return -1;
            return _placedAt[index];
        }

        private Obj PlacedRoot(int placement)
        {
            return placement >= 0 && placement < _placementCount ? _objs[_placedRootId[placement]] : null;
        }

        private void RecordContact(Col col)
        {
            if (!_recording) return;
            Obj owner = _objs[col.Id.Owner];
            if (owner.PlacementIndex >= 0) _contacted[owner.PlacementIndex] = true;
        }

        private void RecordBallTravel()
        {
            float dx = _hasLast ? _px - _lastX : 0f;
            float dy = _hasLast ? _py - _lastY : 0f;
            _lastX = _px;
            _lastY = _py;
            _hasLast = true;
            float moved = (float)Math.Sqrt(dx * dx + dy * dy);
            if (moved < TeleportThreshold) _travelled += moved;
        }

        private void RecordProjectiles()
        {
            for (int i = 0; i < _projs.Count; i++)
            {
                Proj proj = _projs[i];
                if (proj.Consumed) continue;
                float cx = proj.X + proj.OffX;
                float cy = proj.Y + proj.OffY;
                int x0 = WorldToCellX(cx - proj.Radius + RecorderSideShrink);
                int x1 = WorldToCellX(cx + proj.Radius - RecorderSideShrink);
                int y0 = WorldToCellY(cy - proj.Radius + RecorderSideShrink);
                int y1 = WorldToCellY(cy + proj.Radius - RecorderSideShrink);
                if (x1 < x0) (x0, x1) = (x1, x0);
                if (y1 < y0) (y0, y1) = (y1, y0);
                for (int x = x0; x <= x1; x++)
                {
                    for (int y = y0; y <= y1; y++)
                    {
                        MarkCell(x, y);
                        int placement = PlacementAt(x, y);
                        if (placement >= 0) _contacted[placement] = true;
                    }
                }
            }
        }

        private void CheckLaserBlocks()
        {
            for (int i = 0; i < _laserChecks.Count; i++)
            {
                LaserCheck check = _laserChecks[i];
                Obj laser = _objs[check.LaserId];
                if (laser.On) continue;
                Obj placed = PlacedRoot(check.Placement);
                if (placed == null || !BlocksLaser(placed)) continue;
                int beams = laser.Active ? laser.BeamCount : 0;
                if (beams == check.Distance - 1) _contacted[check.Placement] = true;
            }
        }

        private void CheckShiftBlocks()
        {
            for (int i = 0; i < _shiftInfos.Count; i++)
            {
                ShiftInfo info = _shiftInfos[i];
                Obj shift = _objs[info.ShiftId];
                int tx = shift.On ? info.AwayX : info.HomeX;
                int ty = shift.On ? info.AwayY : info.HomeY;
                if (shift.X == tx && shift.Y == ty) continue;
                int placement = PlacementAt(tx, ty);
                if (placement < 0) continue;
                Obj placed = PlacedRoot(placement);
                if (placed != null && IsSolid(placed)) _contacted[placement] = true;
            }
        }

        private void CheckWindCells()
        {
            if (_windCells.Count == 0) return;
            int bx = WorldToCellX(_px);
            int by = WorldToCellY(_py);
            for (int i = 0; i < _windCells.Count; i++)
            {
                Obj cell = _objs[_windCells[i]];
                if (cell.X != bx || cell.Y != by) continue;
                int tx = cell.X + cell.Def.DirX;
                int ty = cell.Y + cell.Def.DirY;
                MarkCell(tx, ty);
                int placement = PlacementAt(tx, ty);
                if (placement < 0) continue;
                Obj placed = PlacedRoot(placement);
                if (placed != null && IsSolid(placed)) _contacted[placement] = true;
            }
        }

        private void CheckWindLanes()
        {
            for (int i = 0; i < _winds.Count; i++)
            {
                Obj wind = _objs[_winds[i]];
                int dx = wind.Def.DirX;
                int dy = wind.Def.DirY;
                if (dx == 0 && dy == 0) continue;
                int x = wind.X + dx * (wind.LaneCount + 1);
                int y = wind.Y + dy * (wind.LaneCount + 1);
                if (!IsInsideMap(x, y)) continue;
                int placement = PlacementAt(x, y);
                if (placement < 0) continue;
                Obj placed = PlacedRoot(placement);
                if (placed != null && IsSolid(placed)) _contacted[placement] = true;
            }
        }

        // ── 같은 상태 반복 감지 ──────────────────────────────────────────

        // 공이 상호작용을 적용한 순간의 전체 상태가 전에 있었던 상태와 같으면, 결정적이므로 영원히 반복된다 → 미종료
        private void CheckRepeat()
        {
            if (_end != null || !_running || _dying) return;
            ulong hash = HashState();
            if (!_seenStates.Add(hash))
            {
                _end = SimOutcome.Timeout;
                _endByLoop = true;
            }
        }

        private ulong HashState()
        {
            ulong h = 1469598103934665603UL;
            Mix(ref h, Bits(_px));
            Mix(ref h, Bits(_py));
            MixMove(ref h, _cur);
            Mix(ref h, (ulong)_suspended.Count);
            for (int i = 0; i < _suspended.Count; i++) MixMove(ref h, _suspended[i]);
            Mix(ref h, Bits(_tempEndX));
            Mix(ref h, Bits(_tempEndY));
            Mix(ref h, (ulong)(uint)_tempSteps);
            Mix(ref h, (ulong)(uint)_wallReturn);
            Mix(ref h, (ulong)(uint)_transportExit);
            Mix(ref h, (ulong)(uint)_stars);
            Mix(ref h, (ulong)(uint)_material);
            for (int i = 0; i < _objs.Count; i++)
            {
                Obj o = _objs[i];
                ulong flags = (o.Active ? 1UL : 0) | (o.On ? 2UL : 0) | (o.Slash ? 4UL : 0) | (o.Broken ? 8UL : 0) |
                              (o.Collected ? 16UL : 0) | (o.HasHome ? 32UL : 0) | ((ulong)(byte)(o.Prepared + 1) << 8);
                Mix(ref h, flags);
                Mix(ref h, ((ulong)(uint)o.X << 32) | (uint)o.Y);
                Mix(ref h, ((ulong)(uint)o.Hits << 32) | (uint)o.ActiveSides);
                Mix(ref h, (ulong)(uint)o.BeamCount);
            }
            ulong overlaps = 0;
            for (int i = 0; i < _overlaps.Count; i++) overlaps += Spread(_overlaps[i]);
            Mix(ref h, overlaps);
            Mix(ref h, (ulong)_projs.Count);
            for (int i = 0; i < _projs.Count; i++)
            {
                Proj p = _projs[i];
                Mix(ref h, p.Consumed ? 1UL : 0);
                Mix(ref h, Bits(p.X));
                Mix(ref h, Bits(p.Y));
                MixMove(ref h, p.Move);
                Mix(ref h, p.HasBefore ? 1UL : 0);
                if (p.HasBefore)
                {
                    MixMove(ref h, p.Before);
                    Mix(ref h, Bits(p.WindEndX));
                    Mix(ref h, Bits(p.WindEndY));
                }
                Mix(ref h, (ulong)(uint)p.OwnerId);
                ulong handled = 0;
                for (int n = 0; n < p.Handled.Count; n++) handled += Spread(p.Handled[n]);
                Mix(ref h, handled);
            }
            return h;
        }

        private static ulong Spread(Cid id)
        {
            ulong value = ((ulong)id.Type << 56) ^ ((ulong)(uint)id.Owner << 24) ^ (uint)id.Sub;
            value ^= value >> 33;
            value *= 0xff51afd7ed558ccdUL;
            value ^= value >> 33;
            value *= 0xc4ceb9fe1a85ec53UL;
            value ^= value >> 33;
            return value;
        }

        private static void MixMove(ref ulong h, Mv move)
        {
            Mix(ref h, move.Id == 0 ? 0xFFFFUL : (((ulong)(uint)(move.Dx + 2)) | ((ulong)(uint)(move.Dy + 2) << 8) | (move.Temp ? 1UL << 16 : 0) | ((ulong)(uint)move.Cells << 20)));
        }

        private static void Mix(ref ulong h, ulong value)
        {
            h ^= value + 0x9e3779b97f4a7c15UL + (h << 6) + (h >> 2);
            h *= 1099511628211UL;
        }

        private static ulong Bits(float value)
        {
            return (ulong)(uint)BitConverter.SingleToInt32Bits(value);
        }
    }
}
