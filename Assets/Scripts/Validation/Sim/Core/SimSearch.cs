// 역할: 시뮬레이터로 모든 배치 경우를 탐색해 정답·근접 실패·무작위 재검증 경우를 고른다. 실행한 모든 경우는 파일에 한 줄씩 쓴다.
// 의존: SimEngine, SimModel
// 비고: Unity API를 쓰지 않는다 (에디터 백그라운드 스레드에서 돈다).
//       출발 방향 4개를 스레드 4개로 나눠 동시에 탐색하고, 끝나면 방향 순서(아래 → 왼쪽 → 위 → 오른쪽)로 합친다.
//       그래서 런 한도에 걸리지 않는 한 결과(정답·경우 번호·무작위 선택)는 몇 번을 돌려도 같다.
//
//   탐색 규칙 (영향 순서 기반, 탐욕 순서):
//   - 런 R에서 배치 후보 c(종류, 칸)의 "영향 스텝" f_R(c) = c가 놓였다면 관찰됐을 칸·키를 R이 처음 읽은 스텝 (읽지 않았으면 무한대).
//       보통 오브젝트: 자기 칸. 레이저·선풍기: 자기 칸 + 빔·바람 결이 지날 줄 전체.
//       시프트 블록: 자기 칸 + 옮겨 갈 칸 + 같은 번호 스위치 신호. 포탈·파이프: 자기 칸 + 같은 번호 연결 채널.
//   - 배치 S의 정해진 순서: 빈 배치의 런에서 (f, 종류, 칸)이 가장 작은 S의 원소를 먼저 놓고, 그 런에서 다시 가장 작은 원소를 놓는 식으로
//     하나씩 고른다. 이미 놓인 오브젝트가 다른 오브젝트를 읽는 경우(배치한 레이저 빔이 배치한 벽에 막힘 등)도 이 순서가 다룬다.
//   - 탐색은 깊이 d의 노드에서 후보 c를 "f가 유한하고, 모든 조상 노드 j에서 (f_j(c), 종류, 칸)이 그 노드에서 고른 원소보다 큰 경우"에만 놓는다.
//     그래서 각 배치는 정해진 순서 하나로만, 정확히 한 번 실행된다.
//   - 놓은 오브젝트가 모두 상호작용한 배치는 반드시 이 순서로 만들어진다: 상호작용(공·발사체 접촉, 레이저 빔 막음, 시프트 막음,
//     바람 막음)은 모두 공·맵 오브젝트나 먼저 놓인 배치 오브젝트가 그 칸을 읽어야 생기고, 그 읽기의 출발점은 결국 공의 접촉이기 때문이다.
//   - 영향을 주지 않은 오브젝트가 있는 배치는 정답이 될 수 없으므로(상호작용 없음) 만들지 않는다.
//
//   무작위 재검증 경우: 정답이 아닌 경우마다 (시드, 출발 방향, 배치)로 64비트 값을 만들고 그 값이 가장 작은 N개를 고른다.
//   실행 순서와 상관없이 같은 시드면 같은 경우가 뽑힌다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Pioneer.Validation.Sim
{
    // 시뮬레이터 탐색기
    public sealed class SimSearch
    {
        private readonly SimMap _map;
        private readonly SimSearchRequest _request;
        private readonly CancellationToken _cancel;
        private readonly int[] _cells;           // 배치 가능 칸 (x, y 쌍)
        private readonly int[] _kindOrder;       // 배치 종류 탐색 순서 (이름순)
        private readonly int _total;
        private int _runCount;
        private int _solutionCount;
        private volatile bool _stopAll;
        private volatile bool _limitHit;
        private volatile bool _stoppedEarly;

        public SimSearch(SimMap map, SimSearchRequest request, CancellationToken cancel = default)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _request = request ?? new SimSearchRequest();
            _cancel = cancel;
            _cells = map.PlaceableCells.ToArray();

            var order = new List<int>();
            for (int i = 0; i < map.Placeables.Count; i++) order.Add(i);
            order.Sort((a, b) => string.CompareOrdinal(map.Placeables[a].TileName, map.Placeables[b].TileName));
            _kindOrder = order.ToArray();
            foreach (SimPlaceable placeable in map.Placeables) _total += Math.Max(0, placeable.Count);
        }

        // 진행 상황 (다른 스레드에서 읽는다)
        public int RunCount => Volatile.Read(ref _runCount);
        public int SolutionCount => Volatile.Read(ref _solutionCount);

        // 탐색 전체를 실행한다
        public SimSearchResult Execute()
        {
            var watch = Stopwatch.StartNew();
            var result = new SimSearchResult();
            var workers = new Worker[4];
            try
            {
                var threads = new Thread[4];
                for (int direction = 0; direction < 4; direction++)
                {
                    string path = string.IsNullOrEmpty(_request.CasesPath) ? string.Empty : _request.CasesPath + ".part" + direction;
                    workers[direction] = new Worker(this, direction, path);
                    Worker worker = workers[direction];
                    threads[direction] = new Thread(worker.Run, 64 * 1024 * 1024) { IsBackground = true, Name = "PioneerSim" + direction };
                    threads[direction].Start();
                }
                foreach (Thread thread in threads) thread.Join();

                foreach (Worker worker in workers)
                {
                    if (!string.IsNullOrEmpty(worker.Error)) throw new InvalidOperationException("탐색 스레드 오류: " + worker.Error);
                }
                Merge(workers, result);
                result.Cancelled = _cancel.IsCancellationRequested;
                result.LimitHit = _limitHit;
                result.StoppedEarly = _stoppedEarly;
                result.Completed = !result.LimitHit && !result.StoppedEarly && !result.Cancelled;
            }
            catch (Exception error)
            {
                result.Error = error.GetType().Name + ": " + error.Message + "\n" + error.StackTrace;
            }
            finally
            {
                foreach (Worker worker in workers) worker?.CloseWriter();
                watch.Stop();
                result.ElapsedSeconds = watch.Elapsed.TotalSeconds;
                result.RunCount = _runCount;
                result.SolutionCount = result.Solutions.Count;
            }
            return result;
        }

        // ── 합치기 ───────────────────────────────────────────────────────

        private void Merge(Worker[] workers, SimSearchResult result)
        {
            // 경우 번호: 방향 순서대로 이어 붙인다
            var offsets = new int[workers.Length];
            int offset = 0;
            for (int i = 0; i < workers.Length; i++)
            {
                offsets[i] = offset;
                offset += workers[i].CaseCount;
            }
            for (int i = 0; i < workers.Length; i++) workers[i].Renumber(offsets[i]);

            var nearMisses = new List<SimCase>();
            var random = new List<(ulong Key, SimCase Case)>();
            foreach (Worker worker in workers)
            {
                result.Solutions.AddRange(worker.Solutions);
                nearMisses.AddRange(worker.NearMisses);
                random.AddRange(worker.RandomHeap);
                result.SimultaneousEnterRuns += worker.SimultaneousRuns;
                if (worker.Death != null && (result.DeathCases.Count == 0 || worker.Death.CellsTravelled < result.DeathCases[0].CellsTravelled))
                {
                    result.DeathCases.Clear();
                    result.DeathCases.Add(worker.Death);
                }
            }

            nearMisses.Sort((a, b) =>
            {
                if (a.Stars != b.Stars) return b.Stars.CompareTo(a.Stars);
                if (a.Placements.Count != b.Placements.Count) return a.Placements.Count.CompareTo(b.Placements.Count);
                return a.Index.CompareTo(b.Index);
            });
            for (int i = 0; i < nearMisses.Count && i < _request.NearMissCount; i++) result.NearMisses.Add(nearMisses[i]);

            random.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (random.Count > _request.RandomCount) random.RemoveRange(_request.RandomCount, random.Count - _request.RandomCount);
            random.Sort((a, b) => a.Case.Index.CompareTo(b.Case.Index));
            foreach (var item in random) result.RandomCases.Add(item.Case);

            if (result.SimultaneousEnterRuns > 0)
            {
                result.Notes.Add($"한 스텝에 공이 여러 콜라이더에 동시에 들어간 런이 {result.SimultaneousEnterRuns}개 있습니다. " +
                                 "이때 어느 오브젝트가 적용될지는 Unity의 콜백 순서에 달려 있어 물리 결과와 다를 수 있습니다.");
            }

            if (!string.IsNullOrEmpty(_request.CasesPath)) MergeCaseFiles(workers, offsets);
        }

        // 방향별 임시 파일을 번호를 고쳐 하나로 합친다
        private void MergeCaseFiles(Worker[] workers, int[] offsets)
        {
            foreach (Worker worker in workers) worker.CloseWriter();
            string folder = Path.GetDirectoryName(_request.CasesPath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            using (var writer = new StreamWriter(_request.CasesPath, false, new UTF8Encoding(false)))
            {
                writer.WriteLine("# 번호\t출발\t배치(종류@(x,y), *는 상호작용 없음)\t결과\t별\t이동칸\t정답\t비고");
                for (int i = 0; i < workers.Length; i++)
                {
                    string part = workers[i].CasesPath;
                    if (string.IsNullOrEmpty(part) || !File.Exists(part)) continue;
                    foreach (string line in File.ReadLines(part, Encoding.UTF8))
                    {
                        int tab = line.IndexOf('\t');
                        if (line.Length > 1 && line[0] == '#' && tab > 1 &&
                            int.TryParse(line.Substring(1, tab - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int local))
                        {
                            writer.Write('#');
                            writer.Write((local + offsets[i]).ToString(CultureInfo.InvariantCulture));
                            writer.WriteLine(line.Substring(tab));
                        }
                    }
                    File.Delete(part);
                }
            }
        }

        // ── 공용 ─────────────────────────────────────────────────────────

        private bool ShouldStop()
        {
            if (_stopAll) return true;
            if (_cancel.IsCancellationRequested)
            {
                _stopAll = true;
                return true;
            }
            return false;
        }

        // 런 한도 안이면 런 하나를 쓴다
        private bool TakeRun()
        {
            int value = Interlocked.Increment(ref _runCount);
            if (value <= _request.MaxRuns) return true;
            Interlocked.Decrement(ref _runCount);
            _limitHit = true;
            _stopAll = true;
            return false;
        }

        private void NotifySolution()
        {
            int count = Interlocked.Increment(ref _solutionCount);
            if (_request.StopAtSecondSolution && count >= 2)
            {
                _stoppedEarly = true;
                _stopAll = true;
            }
        }

        private int CellOrder(int x, int y) => (y - _map.MinY) * Math.Max(1, _map.MaxX - _map.MinX) + (x - _map.MinX);

        // 경우 한 줄 (파일용)
        public static string CaseLine(SimCase record)
        {
            var builder = new StringBuilder();
            builder.Append('#').Append(record.Index).Append('\t').Append(SimDirections.Names[record.Direction & 3]).Append('\t');
            if (record.Placements.Count == 0) builder.Append("(배치 없음)");
            for (int i = 0; i < record.Placements.Count; i++)
            {
                SimPlacement placement = record.Placements[i];
                if (i > 0) builder.Append(", ");
                builder.Append(placement.TileName).Append("@(").Append(placement.X).Append(',').Append(placement.Y).Append(')');
                if (!placement.Interacted) builder.Append('*');
            }
            builder.Append('\t').Append(record.Outcome).Append('\t').Append(record.Stars).Append('\t')
                .Append(record.CellsTravelled.ToString("0.0", CultureInfo.InvariantCulture)).Append('\t')
                .Append(record.IsSolution ? "정답" : string.Empty).Append('\t').Append(record.Note ?? string.Empty);
            return builder.ToString();
        }

        private static string Append(string note, string addition)
        {
            return string.IsNullOrEmpty(note) ? addition : note + " / " + addition;
        }

        // ── 방향 하나를 맡는 탐색기 ──────────────────────────────────────

        private sealed class Worker
        {
            private readonly SimSearch _owner;
            private readonly SimMap _map;
            private readonly SimSearchRequest _request;
            private readonly int _direction;
            private readonly SimEngine _engine;
            private readonly List<SimPlacementInput> _placements = new List<SimPlacementInput>();
            private readonly List<SimPlacementInput> _runOrder = new List<SimPlacementInput>(); // 실제로 놓는 순서 (칸 순서)
            private readonly int[] _remaining;
            private readonly List<int[]> _snapshots = new List<int[]>();
            private readonly List<(int F, int Kind, int Cell)> _chosen = new List<(int, int, int)>();
            private readonly HashSet<SimCase> _allKept = new HashSet<SimCase>(); // 번호를 다시 매길 경우들
            private StreamWriter _writer;

            public readonly List<SimCase> Solutions = new List<SimCase>();
            public readonly List<SimCase> NearMisses = new List<SimCase>();
            public readonly List<(ulong Key, SimCase Case)> RandomHeap = new List<(ulong, SimCase)>();
            public SimCase Death;
            public int CaseCount;
            public int SimultaneousRuns;
            public string Error;
            public readonly string CasesPath;

            public Worker(SimSearch owner, int direction, string casesPath)
            {
                _owner = owner;
                _map = owner._map;
                _request = owner._request;
                _direction = direction;
                _engine = new SimEngine(_map);
                _remaining = new int[_map.Placeables.Count];
                for (int i = 0; i < _remaining.Length; i++) _remaining[i] = Math.Max(0, _map.Placeables[i].Count);
                CasesPath = casesPath;
            }

            public void Run()
            {
                try
                {
                    if (!string.IsNullOrEmpty(CasesPath))
                    {
                        string folder = Path.GetDirectoryName(CasesPath);
                        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                        _writer = new StreamWriter(CasesPath, false, new UTF8Encoding(false));
                    }
                    Explore();
                }
                catch (Exception error)
                {
                    Error = error.GetType().Name + ": " + error.Message + "\n" + error.StackTrace;
                    _owner._stopAll = true;
                }
                finally
                {
                    CloseWriter();
                }
            }

            public void CloseWriter()
            {
                _writer?.Dispose();
                _writer = null;
            }

            // 방향 안의 번호(1부터)에 앞 방향들의 경우 수를 더한다
            public void Renumber(int offset)
            {
                foreach (SimCase record in _allKept) record.Index += offset;
            }

            // 지금 배치로 런을 실행하고 기록한 뒤, 탐욕 순서 조건을 만족하는 다음 오브젝트를 하나씩 더 놓아 본다
            private void Explore()
            {
                if (_owner.ShouldStop() || !_owner.TakeRun()) return;

                // 놓는 순서(= MapRoot 등록 순서)는 동시 진입·신호 순서에 영향을 준다. 탐색 순서와 상관없이 같은 배치는
                // 같은 런이 되도록 항상 칸 순서(y, x)로 놓고, 그 순서대로 기록한다 (물리 재검증도 기록 순서대로 놓는다).
                _runOrder.Clear();
                _runOrder.AddRange(_placements);
                _runOrder.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
                SimRunResult run = _engine.Run(_direction, _runOrder, _request.MaxCells);
                Record(run);
                if (_owner.ShouldStop()) return;
                if (_placements.Count >= _owner._total) return;

                int depth = _placements.Count;
                while (_snapshots.Count <= depth) _snapshots.Add(new int[_engine.KeyCount]);
                int[] reads = _snapshots[depth];
                _engine.CopyFirstReads(reads);

                // 엔진 상태는 다음 런에서 바뀌므로 후보를 먼저 모은다
                int[] cells = _owner._cells;
                int[] kindOrder = _owner._kindOrder;
                var candidates = new List<(int F, int Kind, int Cell, int Placeable, int X, int Y)>();
                for (int k = 0; k < kindOrder.Length; k++)
                {
                    int placeable = kindOrder[k];
                    if (_remaining[placeable] <= 0) continue;
                    for (int i = 0; i + 1 < cells.Length; i += 2)
                    {
                        int x = cells[i];
                        int y = cells[i + 1];
                        if (IsOccupied(x, y)) continue;
                        int f = Influence(reads, placeable, x, y);
                        if (f == SimEngine.Never) continue;
                        int cell = _owner.CellOrder(x, y);
                        if (!AfterAllChosen(placeable, k, cell, x, y, depth)) continue;
                        candidates.Add((f, k, cell, placeable, x, y));
                    }
                }
                candidates.Sort((a, b) =>
                {
                    int compare = a.F.CompareTo(b.F);
                    if (compare != 0) return compare;
                    compare = a.Kind.CompareTo(b.Kind);
                    return compare != 0 ? compare : a.Cell.CompareTo(b.Cell);
                });

                while (_chosen.Count <= depth) _chosen.Add(default);
                foreach (var candidate in candidates)
                {
                    if (_owner.ShouldStop()) return;
                    _chosen[depth] = (candidate.F, candidate.Kind, candidate.Cell);
                    _placements.Add(new SimPlacementInput { PlaceableIndex = candidate.Placeable, X = candidate.X, Y = candidate.Y });
                    _remaining[candidate.Placeable]--;
                    Explore();
                    _remaining[candidate.Placeable]++;
                    _placements.RemoveAt(_placements.Count - 1);
                }
            }

            // 모든 조상 노드에서, 그때 고른 원소보다 이 후보가 뒤에 오는지 (아니면 그 노드에서 이 후보가 먼저 골라졌어야 한다)
            private bool AfterAllChosen(int placeable, int kind, int cell, int x, int y, int depth)
            {
                for (int j = 0; j < depth; j++)
                {
                    int f = Influence(_snapshots[j], placeable, x, y);
                    (int F, int Kind, int Cell) chosen = _chosen[j];
                    if (f > chosen.F) continue;
                    if (f < chosen.F) return false;
                    if (kind > chosen.Kind) continue;
                    if (kind < chosen.Kind || cell <= chosen.Cell) return false;
                }
                return true;
            }

            private bool IsOccupied(int x, int y)
            {
                for (int i = 0; i < _placements.Count; i++)
                {
                    if (_placements[i].X == x && _placements[i].Y == y) return true;
                }
                return false;
            }

            // 런의 키별 처음 읽은 스텝(reads) 기준으로, 배치 종류 placeable을 (x, y)에 놓았을 때의 영향 스텝
            private int Influence(int[] reads, int placeable, int x, int y)
            {
                SimObjectDef def = _map.Templates[_map.Placeables[placeable].TemplateIndex];
                int f = Read(reads, _engine.CellIndex(x, y));
                switch (def.Kind)
                {
                    case SimKind.Laser:
                        f = Math.Min(f, LineInfluence(reads, x, y, def.DirX, def.DirY, true));
                        break;
                    case SimKind.Wind:
                        f = Math.Min(f, LineInfluence(reads, x, y, def.DirX, def.DirY, false));
                        break;
                    case SimKind.Shift:
                        f = Math.Min(f, Read(reads, _engine.CellIndex(x + def.DirX, y + def.DirY)));
                        f = Math.Min(f, Read(reads, _engine.SwitchKey(def.Index)));
                        break;
                    case SimKind.Portal:
                    case SimKind.Pipe:
                        f = Math.Min(f, Read(reads, _engine.ChannelKey(def.Kind, def.Index)));
                        break;
                }
                return f;
            }

            private static int Read(int[] reads, int key)
            {
                return key >= 0 && key < reads.Length ? reads[key] : SimEngine.Never;
            }

            private int LineInfluence(int[] reads, int x, int y, int dx, int dy, bool tileBounds)
            {
                if (dx == 0 && dy == 0) return SimEngine.Never;
                int f = SimEngine.Never;
                for (int cx = x + dx, cy = y + dy; ; cx += dx, cy += dy)
                {
                    bool inside = tileBounds ? _engine.IsInsideTiles(cx, cy) : _engine.IsInsideMap(cx, cy);
                    if (!inside) break;
                    f = Math.Min(f, Read(reads, _engine.CellIndex(cx, cy)));
                }
                return f;
            }

            // ── 기록 ─────────────────────────────────────────────────

            private void Record(SimRunResult run)
            {
                var record = new SimCase
                {
                    Index = ++CaseCount,
                    Direction = _direction,
                    Outcome = run.Outcome,
                    Stars = run.Stars,
                    CellsTravelled = run.CellsTravelled,
                    AllInteracted = run.AllInteracted,
                    EndedByLoop = run.EndedByLoop,
                    SimultaneousEnters = run.SimultaneousEnters,
                };
                for (int i = 0; i < _runOrder.Count; i++)
                {
                    record.Placements.Add(new SimPlacement
                    {
                        X = _runOrder[i].X,
                        Y = _runOrder[i].Y,
                        TileName = _map.Placeables[_runOrder[i].PlaceableIndex].TileName,
                        Interacted = i < run.Interacted.Length && run.Interacted[i],
                    });
                }
                record.IsSolution = run.Outcome == SimOutcome.Clear && run.AllInteracted;
                if (run.Outcome == SimOutcome.Clear && !run.AllInteracted) record.Note = "클리어했지만 쓰이지 않은 배치 오브젝트가 있어 정답에서 제외";
                if (run.EndedByLoop) record.Note = Append(record.Note, "같은 상태 반복·맵 밖 이탈로 미종료 판단");
                if (run.SimultaneousEnters > 0)
                {
                    record.Note = Append(record.Note, $"동시 진입 {run.SimultaneousEnters}회");
                    SimultaneousRuns++;
                }

                _writer?.WriteLine(CaseLine(record));

                if (record.IsSolution)
                {
                    Keep(record);
                    Solutions.Add(record);
                    _owner.NotifySolution();
                    return;
                }
                ConsiderNearMiss(record);
                ConsiderRandom(record);
                ConsiderDeath(record);
            }

            private void Keep(SimCase record)
            {
                _allKept.Add(record);
            }

            private void ConsiderNearMiss(SimCase record)
            {
                if (record.Stars <= 0 || _request.NearMissCount <= 0) return;
                int at = NearMisses.Count;
                while (at > 0 && Better(record, NearMisses[at - 1])) at--;
                if (at >= _request.NearMissCount) return;
                NearMisses.Insert(at, record);
                Keep(record);
                if (NearMisses.Count > _request.NearMissCount) NearMisses.RemoveAt(NearMisses.Count - 1);
            }

            private static bool Better(SimCase a, SimCase b)
            {
                if (a.Stars != b.Stars) return a.Stars > b.Stars;
                return a.Placements.Count < b.Placements.Count;
            }

            private void ConsiderDeath(SimCase record)
            {
                if (record.Outcome != SimOutcome.Died) return;
                if (Death != null && record.CellsTravelled >= Death.CellsTravelled) return;
                Death = record;
                Keep(record);
            }

            // 무작위 선택: 키가 가장 작은 N개 (최대 힙)
            private void ConsiderRandom(SimCase record)
            {
                int limit = _request.RandomCount;
                if (limit <= 0) return;
                ulong key = RandomKey(record);
                if (RandomHeap.Count < limit)
                {
                    RandomHeap.Add((key, record));
                    Keep(record);
                    SiftUp(RandomHeap.Count - 1);
                }
                else if (key < RandomHeap[0].Key)
                {
                    RandomHeap[0] = (key, record);
                    Keep(record);
                    SiftDown(0);
                }
            }

            private ulong RandomKey(SimCase record)
            {
                ulong h = 14695981039346656037UL ^ (ulong)(uint)_request.RandomSeed;
                h = Hash(h, (ulong)record.Direction);
                var parts = new List<string>();
                foreach (SimPlacement placement in record.Placements) parts.Add($"{placement.X},{placement.Y}:{placement.TileName}");
                parts.Sort(StringComparer.Ordinal);
                foreach (string part in parts)
                {
                    foreach (char c in part) h = Hash(h, c);
                    h = Hash(h, 0x7C);
                }
                h ^= h >> 31;
                h *= 0x7fb5d329728ea185UL;
                h ^= h >> 27;
                return h;
            }

            private static ulong Hash(ulong h, ulong value)
            {
                h ^= value;
                h *= 1099511628211UL;
                return h;
            }

            private void SiftUp(int index)
            {
                while (index > 0)
                {
                    int parent = (index - 1) / 2;
                    if (RandomHeap[parent].Key >= RandomHeap[index].Key) break;
                    (RandomHeap[parent], RandomHeap[index]) = (RandomHeap[index], RandomHeap[parent]);
                    index = parent;
                }
            }

            private void SiftDown(int index)
            {
                while (true)
                {
                    int left = index * 2 + 1;
                    int right = left + 1;
                    int largest = index;
                    if (left < RandomHeap.Count && RandomHeap[left].Key > RandomHeap[largest].Key) largest = left;
                    if (right < RandomHeap.Count && RandomHeap[right].Key > RandomHeap[largest].Key) largest = right;
                    if (largest == index) break;
                    (RandomHeap[largest], RandomHeap[index]) = (RandomHeap[index], RandomHeap[largest]);
                    index = largest;
                }
            }
        }
    }
}