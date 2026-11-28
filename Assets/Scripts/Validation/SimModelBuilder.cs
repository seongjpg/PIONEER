// 역할: 플레이 모드의 실제 맵(MapRoot·GridObject·콜라이더·공)을 읽어 시뮬레이터 모델(SimMap)을 만든다.
//       배치 오브젝트는 빈칸에 한 번씩 실제로 놓아 보고(트리거 내부 오브젝트 생성·레이저 회전까지 끝난 뒤) 원형을 기록한 다음 치운다.
// 의존: MapRoot·MapGrid·GridObject와 각 오브젝트 스크립트, BallController, Pioneer.Validation.Sim(SimModel), ValidationUtil
// 비고: 에디터 전용. 게임 스크립트를 고치지 않고 비공개 직렬화 필드를 리플렉션으로 읽는다(필드 이름이 바뀌면 Unsupported에 적힌다).
//       시뮬레이터가 모르는 오브젝트·콜라이더가 있으면 Map을 null로 두고 Unsupported에 이유를 적는다 → 세션이 예전 물리 탐색으로 넘어간다.
//       콜라이더는 Box·Circle만 정확히 옮긴다(회전은 90도 단위만). 접촉 여유 거리(ContactSkin)는 Physics2D.Distance로 실제 값을 잰다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Pioneer.Ball;
using Pioneer.Objects;
using Pioneer.ReverseBall;
using Pioneer.Templet;
using Pioneer.Validation.Sim;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pioneer.Validation
{
    // 시뮬레이터 모델 생성기
    public class SimModelBuilder
    {
        private readonly StringBuilder _unsupported = new StringBuilder();
        private readonly List<string> _notes = new List<string>();
        private MapRoot _map;
        private MapGrid _grid;
        private Collider2D _ballCollider;

        // 만든 모델 (만들지 못했으면 null)
        public SimMap Map { get; private set; }
        // 시뮬레이터를 쓰지 못하는 이유 (쓸 수 있으면 빈 문자열)
        public string Unsupported => _unsupported.ToString();
        // 근사·참고 사항 (결과 로그에 적는다)
        public IReadOnlyList<string> Notes => _notes;

        public IEnumerator Build(MapRoot map, BallController ball, Action<string> reportProgress)
        {
            _map = map;
            _grid = map.MapGrid;
            Map = null;

            foreach (ReverseBallController reverse in Object.FindObjectsByType<ReverseBallController>(FindObjectsSortMode.None))
            {
                if (reverse != null) Fail("데칼코마니 공(ReverseBallController)이 씬에 있습니다.");
            }

            map.RemoveAllPlaced();
            yield return null;
            yield return new WaitForFixedUpdate();

            var model = new SimMap { SceneName = map.gameObject.scene.name, RequiredStarCount = map.RequiredStarCount };
            ReadGrid(model);
            ReadBall(model, ball);

            List<GridObject> objects = ValidationUtil.GetField<List<GridObject>>(map, "_objects");
            if (objects == null)
            {
                Fail("MapRoot._objects를 읽지 못했습니다 (필드 이름이 바뀌었는지 확인하세요).");
                yield break;
            }
            var indexOf = new Dictionary<GridObject, int>();
            for (int i = 0; i < objects.Count; i++) if (objects[i] != null) indexOf[objects[i]] = i;
            for (int i = 0; i < objects.Count; i++)
            {
                GridObject gridObject = objects[i];
                SimObjectDef def = gridObject != null ? BuildDef(gridObject, gridObject.Cell) : new SimObjectDef();
                model.Objects.Add(def);
            }
            for (int i = 0; i < objects.Count; i++) LinkTrigger(objects[i], indexOf, model.Objects, i);

            if (reportProgress != null) reportProgress($"{model.SceneName}: 배치 오브젝트 원형 읽기");
            yield return ReadPlaceables(model);

            model.ContactSkin = MeasureSkin(objects);

            if (_unsupported.Length > 0) yield break;
            Map = model;
        }

        private void Fail(string reason)
        {
            if (_unsupported.Length > 0) _unsupported.Append(' ');
            _unsupported.Append(reason);
        }

        // ── 격자·공 ──────────────────────────────────────────────────────

        private void ReadGrid(SimMap model)
        {
            Vector3 c00 = _grid.CellToWorldCenter(Vector3Int.zero);
            Vector3 c11 = _grid.CellToWorldCenter(new Vector3Int(1, 1, 0));
            Vector3 c10 = _grid.CellToWorldCenter(new Vector3Int(1, 0, 0));
            if (Mathf.Abs(c10.y - c00.y) > 1e-4f) Fail("격자가 회전돼 있습니다 (시뮬레이터는 축 정렬 격자만 지원).");
            model.CellSizeX = c11.x - c00.x;
            model.CellSizeY = c11.y - c00.y;
            model.OriginX = c00.x - model.CellSizeX * 0.5f;
            model.OriginY = c00.y - model.CellSizeY * 0.5f;
            if (Mathf.Abs(model.CellSizeX - 1f) > 1e-4f || Mathf.Abs(model.CellSizeY - 1f) > 1e-4f)
                _notes.Add($"칸 크기가 1이 아닙니다 ({model.CellSizeX}, {model.CellSizeY}). 공 속도는 게임과 같이 '칸 크기 1' 기준으로 계산합니다.");

            BoundsInt bounds = _grid.CellBounds;
            model.MinX = bounds.xMin;
            model.MinY = bounds.yMin;
            model.MaxX = bounds.xMax;
            model.MaxY = bounds.yMax;

            Tilemap tilemap = ValidationUtil.GetField<Tilemap>(_map, "_objectTilemap");
            BoundsInt tiles = tilemap != null ? tilemap.cellBounds : bounds;
            model.TileMinX = tiles.xMin;
            model.TileMinY = tiles.yMin;
            model.TileMaxX = tiles.xMax;
            model.TileMaxY = tiles.yMax;

            Vector3Int spawn = _grid.SpawnCell;
            model.SpawnX = spawn.x;
            model.SpawnY = spawn.y;

            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    if (!_grid.CanPlace(new Vector3Int(x, y, 0))) continue;
                    model.PlaceableCells.Add(x);
                    model.PlaceableCells.Add(y);
                }
            }
            model.FixedDeltaTime = Time.fixedDeltaTime;
        }

        private void ReadBall(SimMap model, BallController ball)
        {
            model.BallCellsPerSecond = ValidationUtil.HasField(ball, "_cellsPerSecond") ? ValidationUtil.GetField<float>(ball, "_cellsPerSecond") : 7.5f;
            model.DeathSteps = ValidationUtil.HasField(ball, "_deathEffectSteps") ? ValidationUtil.GetField<int>(ball, "_deathEffectSteps") : 25;
            _ballCollider = ball.GetComponent<Collider2D>();
            if (_ballCollider == null)
            {
                Fail("공에 Collider2D가 없습니다.");
                return;
            }
            Rigidbody2D body = ball.GetComponent<Rigidbody2D>();
            Vector2 reference = body != null ? body.position : (Vector2)ball.transform.position;
            SimShape shape = ShapeOf(_ballCollider, reference, "공");
            if (shape != null) model.BallShape = shape;
            model.BallIsTrigger = _ballCollider.isTrigger;
        }

        // ── 오브젝트 ─────────────────────────────────────────────────────

        private SimObjectDef BuildDef(GridObject gridObject, Vector3Int cell)
        {
            var def = new SimObjectDef
            {
                Name = gridObject.name,
                X = cell.x,
                Y = cell.y,
                Active = gridObject.gameObject.activeSelf,
                Kind = KindOf(gridObject),
            };
            if (def.Kind == SimKind.Unknown)
            {
                Fail($"시뮬레이터가 모르는 오브젝트 '{gridObject.GetType().Name}'({gridObject.name})가 있습니다.");
                return def;
            }

            ReadFields(gridObject, def);
            ReadShapes(gridObject, cell, def);
            return def;
        }

        private static SimKind KindOf(GridObject gridObject)
        {
            switch (gridObject)
            {
                case WallObject _: return SimKind.Wall;
                case BorderObject _: return SimKind.Border;
                case StarObject _: return SimKind.Star;
                case SwitchObject _: return SimKind.Switch;
                case ForgeObject _: return SimKind.Forge;
                case Rotate90Object _: return SimKind.Rotate90;
                case RotateReflector _: return SimKind.RotateReflector;
                case PortalObject _: return SimKind.Portal;
                case PipeObject _: return SimKind.Pipe;
                case LaserObject _: return SimKind.Laser;
                case ShiftBlockObject _: return SimKind.Shift;
                case ToggleBlockObject _: return SimKind.Toggle;
                case BreakableWallObject _: return SimKind.Breakable;
                case WindObject _: return SimKind.Wind;
                case WindCellObject _: return SimKind.WindCell;
                case ShootingBlockObject _: return SimKind.Shooter;
                case Trigger _: return SimKind.Trigger;
                default: return SimKind.Unknown;
            }
        }

        private void ReadFields(GridObject gridObject, SimObjectDef def)
        {
            switch (gridObject)
            {
                case StarObject star:
                    def.Collected = Field<bool>(star, "_isCollected");
                    break;
                case SwitchObject sw:
                    def.Index = sw.index;
                    def.On = sw.IsOn;
                    break;
                case ForgeObject forge:
                    def.Material = (int)Field<BallMaterial>(forge, "_material");
                    break;
                case Rotate90Object rotate:
                    def.Slash = Field<bool>(rotate, "isSlash");
                    break;
                case RotateReflector reflector:
                    def.Slash = Field<bool>(reflector, "_isSlash");
                    break;
                case PortalObject portal:
                    def.Index = Field<int>(portal, "portalIndex");
                    break;
                case PipeObject pipe:
                    def.Index = Field<int>(pipe, "pipeIndex");
                    Vector2Int opening = Field<Vector2Int>(pipe, "openingDirection");
                    def.DirX = opening.x;
                    def.DirY = opening.y;
                    break;
                case LaserObject laser:
                    def.Index = laser.switchIndex;
                    def.DirX = laser.direction.x;
                    def.DirY = laser.direction.y;
                    def.On = laser.isOn;
                    ReadBeam(laser, def);
                    break;
                case ShiftBlockObject shift:
                    def.Index = shift.switchIndex;
                    def.DirX = shift._direction.x;
                    def.DirY = shift._direction.y;
                    def.On = shift.IsOn;
                    def.HasHome = Field<bool>(shift, "_hasHomeCell");
                    Vector3Int home = Field<Vector3Int>(shift, "_homeCell");
                    def.HomeX = home.x;
                    def.HomeY = home.y;
                    break;
                case ToggleBlockObject toggle:
                    def.Index = toggle.switchIndex;
                    def.On = toggle._isOn;
                    break;
                case BreakableWallObject wall:
                    def.MaxHits = Field<int>(wall, "_maxHits");
                    def.Hits = Field<int>(wall, "_hitCount");
                    def.Broken = Field<bool>(wall, "_isBroken");
                    break;
                case WindObject wind:
                    def.DirX = wind.Direction.x;
                    def.DirY = wind.Direction.y;
                    ReadLane(wind, def);
                    break;
                case WindCellObject windCell:
                    def.DirX = windCell.Direction.x;
                    def.DirY = windCell.Direction.y;
                    break;
                case ShootingBlockObject shooter:
                    ReadShooter(shooter, def);
                    break;
                case Trigger trigger:
                    def.RequiredSides = (int)trigger.RequiredSides;
                    def.ActiveSides = (int)trigger.ActiveSides;
                    break;
            }
        }

        private T Field<T>(object target, string name)
        {
            if (!ValidationUtil.HasField(target, name))
            {
                Fail($"{target.GetType().Name}.{name} 필드를 찾지 못했습니다 (게임 스크립트의 필드 이름이 바뀌었는지 확인하세요).");
                return default;
            }
            return ValidationUtil.GetField<T>(target, name);
        }

        // 트리거와 내부 오브젝트를 서로 잇는다
        private void LinkTrigger(GridObject gridObject, Dictionary<GridObject, int> indexOf, List<SimObjectDef> defs, int index)
        {
            if (!(gridObject is Trigger trigger)) return;
            GridObject content = ValidationUtil.GetField<GridObject>(trigger, "_contentInstance");
            if (content == null) return;
            if (!indexOf.TryGetValue(content, out int contentIndex))
            {
                Fail($"트리거 {trigger.name}의 내부 오브젝트가 맵에 등록되지 않았습니다.");
                return;
            }
            defs[index].ContentIndex = contentIndex;
            defs[contentIndex].ParentIndex = index;
        }

        // 오브젝트에 속한 콜라이더 (내부 오브젝트·빔·바람 결·발사체 콜라이더 제외)
        private void ReadShapes(GridObject gridObject, Vector3Int cell, SimObjectDef def)
        {
            Vector2 reference = _grid.CellToWorldCenter(cell);
            Collider2D gated = GatedCollider(gridObject);
            foreach (Collider2D collider in gridObject.GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.GetComponentInParent<GridObject>(true) != gridObject) continue;
                if (collider.GetComponentInParent<LaserBeam>(true) != null) continue;
                if (collider.GetComponentInParent<WindLaneCell>(true) != null) continue;
                if (collider.GetComponentInParent<ProjectileController>(true) != null) continue;
                bool isGated = collider == gated;
                if (!isGated && !collider.enabled) continue;
                if (collider.gameObject != gridObject.gameObject && !collider.gameObject.activeSelf) continue;

                SimShape shape = ShapeOf(collider, reference, gridObject.name);
                if (shape == null) continue;
                shape.OnSelf = collider.gameObject == gridObject.gameObject;
                shape.Gate = isGated ? SimGate.State : SimGate.Always;
                def.Shapes.Add(shape);
            }
        }

        // 게임 스크립트가 상태에 따라 켜고 끄는 콜라이더
        private static Collider2D GatedCollider(GridObject gridObject)
        {
            switch (gridObject)
            {
                case StarObject star: return ValidationUtil.GetField<Collider2D>(star, "_collider");
                case BreakableWallObject wall: return ValidationUtil.GetField<Collider2D>(wall, "_collider");
                case ToggleBlockObject toggle: return toggle._collider != null ? toggle._collider : toggle.GetComponent<Collider2D>();
                case Trigger trigger: return trigger.GetComponent<BoxCollider2D>();
                default: return null;
            }
        }

        // 콜라이더 → 기준점 기준 모양
        private SimShape ShapeOf(Collider2D collider, Vector2 reference, string owner)
        {
            var shape = new SimShape { IsTrigger = collider.isTrigger };
            Transform transform = collider.transform;
            if (collider is BoxCollider2D box)
            {
                Vector2 half = box.size * 0.5f;
                Vector2 offset = box.offset;
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 local = offset + new Vector2(i % 2 == 0 ? -half.x : half.x, i < 2 ? -half.y : half.y);
                    Vector2 world = transform.TransformPoint(local);
                    min = Vector2.Min(min, world);
                    max = Vector2.Max(max, world);
                }
                if (!IsRightAngle(transform)) _notes.Add($"{owner}: 콜라이더가 90도 단위가 아니게 회전돼 있어 감싸는 사각형으로 근사합니다.");
                shape.Type = SimShapeType.Box;
                shape.CX = (min.x + max.x) * 0.5f - reference.x;
                shape.CY = (min.y + max.y) * 0.5f - reference.y;
                shape.HX = (max.x - min.x) * 0.5f;
                shape.HY = (max.y - min.y) * 0.5f;
                shape.R = box.edgeRadius * MaxScale(transform);
            }
            else if (collider is CircleCollider2D circle)
            {
                Vector2 center = transform.TransformPoint(circle.offset);
                shape.Type = SimShapeType.Circle;
                shape.CX = center.x - reference.x;
                shape.CY = center.y - reference.y;
                shape.R = circle.radius * MaxScale(transform);
            }
            else
            {
                Fail($"{owner}: 시뮬레이터가 모르는 콜라이더 종류 {collider.GetType().Name}가 있습니다 (Box·Circle만 지원).");
                return null;
            }

            if (_ballCollider != null && collider != _ballCollider)
            {
                shape.BallIgnores = Physics2D.GetIgnoreCollision(_ballCollider, collider) ||
                                    Physics2D.GetIgnoreLayerCollision(_ballCollider.gameObject.layer, collider.gameObject.layer);
            }
            return shape;
        }

        private static float MaxScale(Transform transform)
        {
            Vector3 scale = transform.lossyScale;
            return Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        }

        private static bool IsRightAngle(Transform transform)
        {
            float z = Mathf.Repeat(transform.eulerAngles.z, 90f);
            return z < 0.01f || z > 89.99f;
        }

        // ── 레이저 빔·바람 결·발사체 ─────────────────────────────────────

        // RefreshBeam과 같은 회전으로 빔 하나를 잠깐 만들어 모양을 잰다
        private void ReadBeam(LaserObject laser, SimObjectDef def)
        {
            if (laser.beamPrefab == null)
            {
                def.BeamShape = new SimShape();
                return;
            }
            Vector2Int direction = laser.direction;
            float angle = 0f;
            if (direction == Vector2Int.up) angle = 90f;
            else if (direction == Vector2Int.left) angle = 180f;
            else if (direction == Vector2Int.down) angle = 270f;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            Vector3 step = rotation * Vector3.Scale(Vector3.right, laser.transform.lossyScale);
            Vector3 position = laser.transform.position + step;
            GameObject beam = Object.Instantiate(laser.beamPrefab, position, rotation * laser.beamPrefab.transform.localRotation, laser.transform);
            try
            {
                Collider2D collider = beam.GetComponentInChildren<Collider2D>(true);
                if (collider == null)
                {
                    def.BeamShape = new SimShape();
                    _notes.Add($"{laser.name}: 빔 프리팹에 콜라이더가 없어 빔이 공을 죽이지 않습니다.");
                }
                else
                {
                    def.BeamShape = ShapeOf(collider, position, laser.name + " 빔") ?? new SimShape();
                    def.BeamShape.OnSelf = true;
                    def.BeamKills = collider.GetComponent<LaserBeam>() != null;
                }
                def.BeamStepX = step.x;
                def.BeamStepY = step.y;
            }
            finally
            {
                Object.DestroyImmediate(beam);
            }
        }

        private void ReadLane(WindObject wind, SimObjectDef def)
        {
            WindLaneCell prefab = ValidationUtil.GetField<WindLaneCell>(wind, "_lanePrefab");
            if (prefab == null)
            {
                def.LaneShape = new SimShape();
                return;
            }
            Vector3Int cell = wind.Cell + (Vector3Int)wind.Direction;
            Vector3 position = _grid.CellToWorldCenter(cell);
            WindLaneCell lane = Object.Instantiate(prefab, position, Quaternion.identity, wind.transform);
            try
            {
                Collider2D collider = lane.GetComponent<Collider2D>();
                def.LaneShape = collider != null ? ShapeOf(collider, position, wind.name + " 바람 결") ?? new SimShape() : new SimShape();
                def.LaneShape.OnSelf = true;
            }
            finally
            {
                Object.DestroyImmediate(lane.gameObject);
            }
        }

        private void ReadShooter(ShootingBlockObject shooter, SimObjectDef def)
        {
            BoxCollider2D box = shooter.GetComponent<BoxCollider2D>();
            Vector3 center = _grid.CellToWorldCenter(shooter.Cell);
            if (box != null)
            {
                Bounds bounds = box.bounds;
                def.ShooterCenterX = bounds.center.x - center.x;
                def.ShooterCenterY = bounds.center.y - center.y;
                def.ShooterExtentX = bounds.extents.x;
                def.ShooterExtentY = bounds.extents.y;
            }
            ProjectileController prefab = ValidationUtil.GetField<ProjectileController>(shooter, "_projectilePrefab");
            def.HasProjectile = prefab != null;
            if (prefab == null) return;

            CircleCollider2D prefabCircle = prefab.GetComponent<CircleCollider2D>();
            def.ProjectileSpawnRadius = prefabCircle != null ? prefabCircle.radius : 0f;
            def.ProjectileSpeed = ValidationUtil.HasField(prefab, "_cellsPerSecond") ? ValidationUtil.GetField<float>(prefab, "_cellsPerSecond") : 7.5f;

            ProjectileController instance = Object.Instantiate(prefab, shooter.transform.position, Quaternion.identity, shooter.transform);
            try
            {
                CircleCollider2D circle = instance.GetComponent<CircleCollider2D>();
                if (circle != null)
                {
                    Vector3 offset = instance.transform.TransformPoint(circle.offset) - instance.transform.position;
                    def.ProjectileRadius = circle.radius * MaxScale(instance.transform);
                    def.ProjectileOffsetX = offset.x;
                    def.ProjectileOffsetY = offset.y;
                }
            }
            finally
            {
                Object.DestroyImmediate(instance.gameObject);
            }
        }

        // ── 배치 오브젝트 원형 ───────────────────────────────────────────

        private IEnumerator ReadPlaceables(SimMap model)
        {
            PlacementInventory inventory = _map.Inventory;
            if (inventory == null) yield break;

            var seen = new HashSet<PlaceableTile>();
            var names = new HashSet<string>();
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                PlaceableTile tile = inventory.Slots[i].Tile;
                if (tile == null || !seen.Add(tile)) continue;
                if (!names.Add(tile.name)) Fail($"배치 오브젝트 이름 '{tile.name}'이 둘 이상입니다 (결과를 이름으로 재현하므로 이름이 달라야 합니다).");

                int count = inventory.GetRemaining(tile);
                if (!TryFindEmptyCell(out Vector3Int cell))
                {
                    Fail("배치 오브젝트를 시험 삼아 놓을 빈칸이 없습니다.");
                    yield break;
                }
                if (!_map.TryPlace(tile, cell))
                {
                    Fail($"배치 오브젝트 '{tile.name}'을 시험 삼아 놓지 못했습니다.");
                    continue;
                }
                // ObjectTile.StartUp → Trigger.Start(내부 오브젝트 생성) → LaserObject.FixedUpdate(회전·빔) 순서를 기다린다
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                GridObject placed = _map.GetObjectAt(cell);
                if (placed == null)
                {
                    Fail($"배치 오브젝트 '{tile.name}'이 만들어지지 않았습니다.");
                }
                else
                {
                    SimObjectDef template = BuildDef(placed, cell);
                    template.X = 0;
                    template.Y = 0;
                    model.Templates.Add(template);
                    int templateIndex = model.Templates.Count - 1;
                    if (placed is Trigger trigger)
                    {
                        GridObject content = ValidationUtil.GetField<GridObject>(trigger, "_contentInstance");
                        if (content != null)
                        {
                            SimObjectDef contentDef = BuildDef(content, cell);
                            contentDef.X = 0;
                            contentDef.Y = 0;
                            contentDef.ParentIndex = templateIndex;
                            model.Templates.Add(contentDef);
                            template.ContentIndex = model.Templates.Count - 1;
                        }
                    }
                    model.Placeables.Add(new SimPlaceable { TileName = tile.name, Count = count, TemplateIndex = templateIndex });
                }

                _map.TryRemove(cell, out _);
                yield return null;
            }
            _map.RemoveAllPlaced();
            yield return null;
        }

        // 시험 배치에 쓸 첫 번째 배치 가능 칸 (원형은 칸 중앙 기준 상대값만 쓰므로 어느 칸이든 같다)
        private bool TryFindEmptyCell(out Vector3Int cell)
        {
            BoundsInt bounds = _grid.CellBounds;
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    cell = new Vector3Int(x, y, 0);
                    if (_grid.CanPlace(cell)) return true;
                }
            }
            cell = default;
            return false;
        }

        // ── 접촉 여유 거리 ───────────────────────────────────────────────

        // 시뮬레이터의 기하 거리와 Physics2D.Distance의 차이 = 두 콜라이더가 닿았다고 보는 추가 거리
        private float MeasureSkin(List<GridObject> objects)
        {
            float fallback = Physics2D.defaultContactOffset;
            if (!(_ballCollider is CircleCollider2D ball) || !_ballCollider.enabled) return fallback;
            Physics2D.SyncTransforms();
            Vector2 ballCenter = ball.transform.TransformPoint(ball.offset);
            float ballRadius = ball.radius * MaxScale(ball.transform);

            var samples = new List<float>();
            foreach (GridObject gridObject in objects)
            {
                if (gridObject == null || samples.Count >= 7) continue;
                foreach (Collider2D collider in gridObject.GetComponents<Collider2D>())
                {
                    if (!(collider is BoxCollider2D box) || !box.enabled || !box.gameObject.activeInHierarchy || box.edgeRadius > 0f) continue;
                    if (!IsRightAngle(box.transform)) continue;
                    Bounds bounds = box.bounds;
                    float qx = Mathf.Clamp(ballCenter.x, bounds.min.x, bounds.max.x);
                    float qy = Mathf.Clamp(ballCenter.y, bounds.min.y, bounds.max.y);
                    float geometric = Vector2.Distance(ballCenter, new Vector2(qx, qy)) - ballRadius;
                    if (geometric <= 0.05f) continue; // 겹친 경우는 깊이 계산이 달라 쓰지 않는다
                    ColliderDistance2D distance = Physics2D.Distance(_ballCollider, box);
                    if (!distance.isValid) continue;
                    samples.Add(geometric - distance.distance);
                    break;
                }
            }
            if (samples.Count == 0)
            {
                _notes.Add($"접촉 여유 거리를 잴 콜라이더가 없어 Physics2D 기본값 {fallback}을 씁니다.");
                return fallback;
            }
            samples.Sort();
            float skin = Mathf.Clamp(samples[samples.Count / 2], 0f, 0.05f);
            _notes.Add($"접촉 여유 거리 {skin:0.#####} (Physics2D.Distance로 {samples.Count}개 측정)");
            return skin;
        }
    }
}
#endif
