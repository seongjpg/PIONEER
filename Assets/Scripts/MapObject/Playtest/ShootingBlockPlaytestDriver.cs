#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Test
{
    public sealed class ShootingBlockPlaytestDriver : MonoBehaviour
    {
        private const string ScenePath = "Assets/Scenes/ShootingBlockPlaytest.unity";
        private const string ForgePrefabGuid = "90ed5f12d03c4c50aa7012639a048183";

        [SerializeField] private MapRoot _map;
        [SerializeField] private Tilemap _tiles;
        [SerializeField] private BallController _ball;
        [SerializeField] private ShootingBlockObject _shooter;
        [SerializeField] private PlaceableTile _shootUp;
        [SerializeField] private PlaceableTile _shootDown;
        [SerializeField] private PlaceableTile _shootLeft;
        [SerializeField] private PlaceableTile _shootRight;
        [SerializeField] private GridObject _wall;
        [SerializeField] private GridObject _border;
        [SerializeField] private GridObject _spike;
        [SerializeField] private BreakableWallObject _breakable;
        [SerializeField] private GridObject _bronze;
        [SerializeField] private GridObject _silver;
        [SerializeField] private SwitchObject _switch;
        [SerializeField] private GridObject _forge;
        [SerializeField] private ToggleBlockObject _toggle;
        [SerializeField] private GridObject _shift;
        [SerializeField] private Trigger _trigger;
        [SerializeField] private GridObject _portal;
        [SerializeField] private GridObject _pipeLeft;
        [SerializeField] private GridObject _pipeRight;
        [SerializeField] private GridObject _pipeUp;
        [SerializeField] private GridObject _reflector;
        [SerializeField] private GridObject _windCell;
        [SerializeField] private GridObject _wind;
        [SerializeField] private LaserObject _laser;

        private readonly List<GridObject> _objects = new List<GridObject>();
        private readonly List<ProjectileController> _projectiles = new List<ProjectileController>();
        private ShootingBlockObject _firingBlock;
        private Vector3Int _shooterCell;
        private PlaceableTile _shooterTile;
        private Vector2Int _direction;
        private Vector2 _firstProjectilePosition;
        private Vector2 _lastProjectilePosition;
        private int _maxProjectiles;
        private int _approachCells;
        private ProjectileController _firstProjectile;
        private bool _fired;
        private bool _firedAgain;
        private bool _expectShot;
        private bool _alive;
        private bool _ballDied;
        private bool _expectBallDeath;
        private bool _running;
        private string _status;

        // Launch with -batchmode -executeMethod Pioneer.Test.ShootingBlockPlaytestDriver.RunBatch.
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
        }

        private void Start()
        {
            if (Application.isBatchMode) Time.captureFramerate = 60;
            _ball.Died += OnBallDied;
            StartCoroutine(RunCases());
        }

        private void OnDestroy()
        {
            if (_ball != null) _ball.Died -= OnBallDied;
        }

        private void OnBallDied() => _ballDied = true;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 430, 85), GUI.skin.box);
            GUILayout.Label("Shooting Block Playtest");
            GUILayout.Label(_status);
            if (!_running && GUILayout.Button("Run all again")) StartCoroutine(RunCases());
            GUILayout.EndArea();
        }

        private IEnumerator RunCases()
        {
            _running = true;
            var cases = new List<(string Name, Func<Func<bool>> Arrange)>
            {
                ("Wall consumes projectile", () => StopsAt(_wall)),
                ("Projectile passes through map border and collects star beyond it", () =>
                {
                    Place(_border, 2, 0);
                    return CollectAt(4, 0);
                }),
                ("Spike consumes projectile without killing ball", () => StopsAt(_spike)),
                ("Breakable wall takes exactly one hit", ArrangeBreakable),
                ("Bronze is collected and consumes projectile", () => CollectAt(2, 0)),
                ("Projectile collects only the first star it hits", () =>
                {
                    var first = Place(_silver, 2, 0).GetComponent<Collider2D>();
                    var next = Place(_bronze, 4, 0).GetComponent<Collider2D>();
                    return () => !_alive && _ball.Model.CollectedCount == 1 && !first.enabled && next.enabled;
                }),
                ("Projectile activates switch and continues through", ArrangeSwitch),
                ("Projectile activates forge and continues through", ArrangeForge),
                ("Solid toggle consumes projectile", () => ArrangeToggle(false)),
                ("Open toggle passes projectile", () => ArrangeToggle(true)),
                ("Shift block consumes projectile", () => StopsAt(_shift)),
                ("Second shooting block replaces projectile in its incoming direction", () =>
                {
                    Place(_shooter, 2, 0);
                    return CollectAt(4, 0);
                }),
                ("Shooting block chain redirects projectile in the final block's fixed direction", () =>
                {
                    Place(_shooter, 2, 0);
                    Place(_shootUp.ObjectPrefab, 3, 0);
                    return CollectAt(3, 2);
                }),
                ("Projectile hitting a firing face still triggers another shot", () =>
                {
                    _shooterTile = _shootRight;
                    _direction = Vector2Int.up;
                    Place(_shootLeft.ObjectPrefab, 2, 0);
                    return () => _firedAgain && _ball.InteractionDirection == Vector2Int.down;
                }),
                ("Wind source consumes projectile", () => StopsAt(_wind)),
                ("Trigger records entry and projectile continues through", () => ArrangeTrigger(false)),
                ("Projectile opens trigger and collects the exposed star", () => ArrangeTrigger(true)),
                ("Projectile collects exposed star inside an open trigger", ArrangeOpenTrigger),
                ("Portal preserves direction at its partner", () => ArrangeTransport(false)),
                ("Unpaired portal consumes projectile", () => StopsAt(_portal)),
                ("Portal consumes projectile when partner's exit is blocked", ArrangeBlockedPortal),
                ("Pipe exits in partner's opening direction", () => ArrangeTransport(true)),
                ("Pipe consumes projectile entering from the wrong side", () => StopsAt(_pipeRight)),
                ("Pipe kills ball entering from the wrong side", ArrangeBallPipeDeath),
                ("Ball death finishes before a live projectile can collect the last star", ArrangeDeathWithProjectile),
                ("Pipe consumes projectile when partner's exit is blocked", ArrangeBlockedPipe),
                ("Unpaired pipe consumes projectile", () => StopsAt(_pipeLeft)),
                ("Reflector turns projectile north", () =>
                {
                    Place(_reflector, 2, 0);
                    return CollectAt(2, 3);
                }),
                ("Wind cell pushes one cell then restores heading", () => ArrangeWind(false)),
                ("Wind lane pushes one cell then restores heading", () => ArrangeWind(true)),
                ("Laser beam consumes projectile without killing ball", ArrangeLaser)
            };
            AddDirectionCases(cases);
            cases.Add(("Projectile despawns 100 cells above the map", () => ArrangeRangeLimit(Vector2Int.up)));
            cases.Add(("Projectile despawns 100 cells below the map", () => ArrangeRangeLimit(Vector2Int.down)));
            cases.Add(("Projectile despawns 100 cells left of the map", () => ArrangeRangeLimit(Vector2Int.left)));
            cases.Add(("Projectile despawns 100 cells right of the map", () => ArrangeRangeLimit(Vector2Int.right)));

            int passed = 0;
            foreach (var test in cases)
            {
                _status = test.Name;
                _direction = Vector2Int.right;
                _shooterCell = Vector3Int.zero;
                _approachCells = 2;
                _firstProjectile = null;
                _fired = false;
                _firedAgain = false;
                _expectShot = true;
                _alive = false;
                _ballDied = false;
                _expectBallDeath = false;
                _shooterTile = null;
                _maxProjectiles = 0;
                Func<bool> verify = test.Arrange();
                if (_shooterTile == null) _firingBlock = Place(_shooter, _shooterCell.x, _shooterCell.y);
                else _tiles.SetTile(_shooterCell, _shooterTile);
                yield return null;
                if (_shooterTile != null)
                    _firingBlock = _map.GetObjectAt(_shooterCell) as ShootingBlockObject;

                _map.SaveRunState();
                _ball.SetSpawn(_map.MapGrid, _shooterCell - (Vector3Int)(_direction * _approachCells));
                _ball.SetFacing(_direction);
                _ball.Launch(_direction);

                var physicsStep = new WaitForFixedUpdate();
                float timeout = _expectBallDeath ? 2f : 1.14f;
                for (float elapsed = 0f; elapsed < timeout; elapsed += Time.fixedDeltaTime)
                {
                    yield return physicsStep;
                    ObserveProjectile();
                    if (_expectBallDeath && _ballDied) break;
                }

                bool success = _expectBallDeath
                    ? _ballDied && verify()
                    : _fired == _expectShot && !_ballDied && _ball.IsRunning && verify();
                if (success)
                {
                    passed++;
                    Debug.Log($"[Shooting Playtest] PASS {test.Name}");
                }
                else
                {
                    Debug.LogError($"[Shooting Playtest] FAIL {test.Name} (fired={_fired}, alive={_alive}, ballDied={_ballDied}, ballRunning={_ball.IsRunning}, starsCollected={_ball.Model.CollectedCount})");
                }

                _ball.Stop();
                _map.RestoreRunState();
                if (_shooterTile != null) _tiles.SetTile(_shooterCell, null);
                foreach (GridObject instance in _objects) Destroy(instance.gameObject);
                _objects.Clear();
                yield return null;
            }

            _status = $"{passed}/{cases.Count} passed";
            Debug.Log($"[Shooting Playtest] {_status}");
            _running = false;
            if (Application.isBatchMode) EditorApplication.Exit(passed == cases.Count ? 0 : 1);
        }

        private void ObserveProjectile()
        {
            _alive = false;
            if (!_firingBlock) return;
            _firingBlock.GetComponentsInChildren(false, _projectiles);
            _maxProjectiles = Mathf.Max(_maxProjectiles, _projectiles.Count);
            foreach (ProjectileController projectile in _projectiles)
            {
                if (!projectile.isActiveAndEnabled) continue;
                _alive = true;
                _lastProjectilePosition = projectile.GetComponent<Rigidbody2D>().position;
                if (!_fired)
                {
                    _firstProjectile = projectile;
                    _firstProjectilePosition = _lastProjectilePosition;
                }
                else if (!ReferenceEquals(projectile, _firstProjectile))
                {
                    _firedAgain = true;
                }
                _fired = true;
                break;
            }
        }

        private void AddDirectionCases(List<(string Name, Func<Func<bool>> Arrange)> cases)
        {
            var directions = new[]
            {
                (Name: "up", Vector: Vector2Int.up, Tile: _shootUp),
                (Name: "down", Vector: Vector2Int.down, Tile: _shootDown),
                (Name: "left", Vector: Vector2Int.left, Tile: _shootLeft),
                (Name: "right", Vector: Vector2Int.right, Tile: _shootRight)
            };
            foreach (var incoming in directions)
            {
                cases.Add(($"Normal shot from {incoming.Name} movement",
                    () => ArrangeDirection(null, incoming.Vector, incoming.Vector)));
                foreach (var outgoing in directions)
                {
                    bool hitsFiringFace = incoming.Vector == -outgoing.Vector;
                    string result = hitsFiringFace ? "reflects without firing" : "fires";
                    cases.Add(($"Fixed {outgoing.Name} block {result} on {incoming.Name} movement",
                        () => ArrangeDirection(outgoing.Tile, incoming.Vector, outgoing.Vector)));
                }
            }
        }

        private Func<bool> ArrangeDirection(PlaceableTile tile, Vector2Int incoming, Vector2Int outgoing)
        {
            _shooterTile = tile;
            _direction = incoming;
            if (incoming == -outgoing)
            {
                _expectShot = false;
                return () => _maxProjectiles == 0 && _ball.InteractionDirection == outgoing;
            }

            Vector2 center = _map.MapGrid.CellToWorldCenter(Vector3Int.zero);
            Vector2 perpendicular = Vector2.Perpendicular(outgoing);
            return () =>
            {
                Vector2 spawnOffset = _firstProjectilePosition - center;
                Vector2 travel = _lastProjectilePosition - _firstProjectilePosition;
                return _maxProjectiles == 1 && _ball.InteractionDirection == -incoming &&
                    Vector2.Dot(spawnOffset, outgoing) > .5f &&
                    Mathf.Abs(Vector2.Dot(spawnOffset, perpendicular)) < .01f &&
                    Vector2.Dot(travel, outgoing) > .1f &&
                    Mathf.Abs(Vector2.Dot(travel, perpendicular)) < .01f;
            };
        }

        private T Place<T>(T prefab, int x, int y) where T : GridObject
        {
            T instance = Instantiate(prefab, _tiles.transform);
            instance.name = prefab.name;
            instance.Initialize(_map, new Vector3Int(x, y, 0), false);
            _objects.Add(instance);
            return instance;
        }

        private Func<bool> StopsAt(GridObject obstacle)
        {
            Place(obstacle, 2, 0);
            Place(_bronze, 4, 0);
            return () => !_alive && _ball.Model.CollectedCount == 0;
        }

        private Func<bool> ArrangeRangeLimit(Vector2Int direction)
        {
            BoundsInt bounds = _map.MapGrid.CellBounds;
            Vector3Int edge = new Vector3Int(
                direction.x > 0 ? bounds.xMax - 1 : direction.x < 0 ? bounds.xMin : 0,
                direction.y > 0 ? bounds.yMax - 1 : direction.y < 0 ? bounds.yMin : 0,
                0);
            Vector3Int lastAllowedCell = edge + (Vector3Int)direction * 100;
            _direction = direction;
            // 긴 비행 없이 마지막 허용 칸까지 이동한 뒤 소멸하는지 확인한다.
            _shooterCell = lastAllowedCell - (Vector3Int)direction * 2;
            return () => !_alive &&
                (Vector2Int)_map.MapGrid.WorldToCell(_lastProjectilePosition) == (Vector2Int)lastAllowedCell;
        }

        private Func<bool> CollectAt(int x, int y)
        {
            Place(_bronze, x, y);
            return () => !_alive && _ball.Model.CollectedCount == 1;
        }

        private Func<bool> ArrangeBreakable()
        {
            BreakableWallObject wall = Place(_breakable, 2, 0);
            // This prefab takes two hits. It must still stand, then break on one more hit.
            return () =>
            {
                if (_alive || !wall.IsSolid) return false;
                wall.CreateMovement(BallMovement.Straight(Vector2Int.right));
                return !wall.IsSolid;
            };
        }

        private Func<bool> ArrangeSwitch()
        {
            SwitchObject button = Place(_switch, 2, 0);
            ToggleBlockObject toggle = Place(_toggle, 3, 2);
            toggle.switchIndex = button.index;
            toggle.TrySetOn(false);
            Func<bool> collected = CollectAt(4, 0);
            return () => button.IsOn && !toggle.IsSolid && collected();
        }

        private Func<bool> ArrangeForge()
        {
            if (_forge == null)
            {
                // 이미 열려 있던 씬에는 새 프리팹 참조가 아직 없을 수 있다.
                string path = AssetDatabase.GUIDToAssetPath(ForgePrefabGuid);
                if (!string.IsNullOrEmpty(path))
                    _forge = AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<GridObject>();
            }
            if (_forge == null)
            {
                Debug.LogError("[Shooting Playtest] Forge prefab is missing. Assign Forge in the test driver.", this);
                return () => false;
            }

            Place(_forge, 2, 0);
            Func<bool> collected = CollectAt(4, 0);
            return () => _ball.Model.Material == BallMaterial.Iron && collected();
        }

        private Func<bool> ArrangeToggle(bool open)
        {
            Place(_toggle, 2, 0).TrySetOn(open);
            Place(_bronze, 4, 0);
            return () => !_alive && _ball.Model.CollectedCount == (open ? 1 : 0);
        }

        private Func<bool> ArrangeTrigger(bool unlock)
        {
            Trigger trigger = Place(_trigger, 2, 0);
            Collider2D next = Place(_bronze, 4, 0).GetComponent<Collider2D>();
            if (unlock)
            {
                trigger.RegisterEntry(Vector2Int.left);
                trigger.RegisterEntry(Vector2Int.up);
                trigger.RegisterEntry(Vector2Int.down);
            }

            Trigger.Sides expected = unlock ? Trigger.Sides.All : Trigger.Sides.Left;
            return () => trigger.ActiveSides == expected && trigger.IsOpen == unlock &&
                next.enabled == unlock && !_alive && _ball.Model.CollectedCount == 1;
        }

        private Func<bool> ArrangeOpenTrigger()
        {
            Trigger trigger = Place(_trigger, 2, 0);
            trigger.RegisterEntry(Vector2Int.left);
            trigger.RegisterEntry(Vector2Int.right);
            trigger.RegisterEntry(Vector2Int.up);
            trigger.RegisterEntry(Vector2Int.down);
            Collider2D next = Place(_bronze, 4, 0).GetComponent<Collider2D>();
            return () => trigger.IsOpen && next.enabled && !_alive && _ball.Model.CollectedCount == 1;
        }

        private Func<bool> ArrangeTransport(bool pipe)
        {
            Place(pipe ? _pipeLeft : _portal, 2, 0);
            Place(pipe ? _pipeUp : _portal, 3, 3);
            return pipe ? CollectAt(3, 5) : CollectAt(5, 3);
        }

        private Func<bool> ArrangeBallPipeDeath()
        {
            _expectBallDeath = true;
            Place(_pipeRight, -1, 0);
            Place(_pipeLeft, 3, 3);
            return () => !_fired && _ball.InteractionDirection == Vector2Int.right;
        }

        private Func<bool> ArrangeDeathWithProjectile()
        {
            _expectBallDeath = true;
            _approachCells = 3;
            Place(_bronze, -2, 0);
            Place(_silver, -1, 0);
            Place(_spike, -4, 0);
            Collider2D lastStar = Place(_bronze, 5, 0).GetComponent<Collider2D>();
            return () => _fired && !_alive && !_ball.IsRunning &&
                _ball.Model.CollectedCount == 2 && lastStar.enabled;
        }

        private Func<bool> ArrangeBlockedPipe()
        {
            Place(_pipeRight, 3, 3);
            Place(_wall, 4, 3);
            return StopsAt(_pipeLeft);
        }

        private Func<bool> ArrangeBlockedPortal()
        {
            Place(_portal, 3, 3);
            Place(_wall, 4, 3);
            return StopsAt(_portal);
        }

        private Func<bool> ArrangeWind(bool fan)
        {
            _direction = Vector2Int.down;
            if (fan) Place(_wind, -2, -2);
            else Place(_windCell, 0, -2);
            return CollectAt(1, -4);
        }

        private Func<bool> ArrangeLaser()
        {
            LaserObject emitter = Place(_laser, 2, -2);
            emitter.direction = Vector2Int.up;
            emitter.SetOn(false);
            Physics2D.SyncTransforms();
            Vector2 crossing = _map.MapGrid.CellToWorldCenter(new Vector3Int(2, 0, 0));
            bool hasCrossingBeam = Array.Exists(emitter.GetComponentsInChildren<LaserBeam>(),
                beam => beam.TryGetComponent(out Collider2D collider) && collider.OverlapPoint(crossing));
            Place(_bronze, 4, 0);
            return () => hasCrossingBeam && !_alive && _ball.Model.CollectedCount == 0;
        }
    }
}
#endif
