//#if UNITY_EDITOR
//using System;
//using System.Collections;
//using System.Collections.Generic;
//using Pioneer.Ball;
//using Pioneer.Objects;
//using UnityEditor;
//using UnityEditor.SceneManagement;
//using UnityEngine;
//using UnityEngine.Tilemaps;

//namespace Pioneer.Test
//{
//    public sealed class ShootingBlockPlaytestDriver : MonoBehaviour
//    {
//        private const string ScenePath = "Assets/Scenes/ShootingBlockPlaytest.unity";

//        [SerializeField] private MapRoot _map;
//        [SerializeField] private Tilemap _tiles;
//        [SerializeField] private BallController _ball;
//        [SerializeField] private ShootingBlockObject _shooter;
//        [SerializeField] private GridObject _wall;
//        [SerializeField] private GridObject _border;
//        [SerializeField] private GridObject _spike;
//        [SerializeField] private BreakableWallObject _breakable;
//        [SerializeField] private GridObject _bronze;
//        [SerializeField] private GridObject _silver;
//        [SerializeField] private SwitchObject _switch;
//        [SerializeField] private ToggleBlockObject _toggle;
//        [SerializeField] private GridObject _shift;
//        [SerializeField] private Trigger _trigger;
//        [SerializeField] private GridObject _portal;
//        [SerializeField] private GridObject _pipeLeft;
//        [SerializeField] private GridObject _pipeRight;
//        [SerializeField] private GridObject _pipeUp;
//        [SerializeField] private GridObject _reflector;
//        [SerializeField] private GridObject _windCell;
//        [SerializeField] private GridObject _wind;
//        [SerializeField] private LaserObject _laser;

//        private readonly List<GridObject> _objects = new List<GridObject>();
//        private ShootingBlockObject _firingBlock;
//        private Vector2Int _direction;
//        private bool _fired;
//        private bool _alive;
//        private bool _ballDied;
//        private bool _expectBallDeath;
//        private bool _running;
//        private string _status;

//        // Launch with -batchmode -executeMethod Pioneer.Test.ShootingBlockPlaytestDriver.RunBatch.
//        public static void RunBatch()
//        {
//            EditorSceneManager.OpenScene(ScenePath);
//            EditorApplication.EnterPlaymode();
//        }

//        private void Start()
//        {
//            if (Application.isBatchMode) Time.captureFramerate = 60;
//            _ball.Model.Died += OnBallDied;
//            StartCoroutine(RunCases());
//        }

//        private void OnDestroy()
//        {
//            if (_ball != null) _ball.Model.Died -= OnBallDied;
//        }

//        private void OnBallDied() => _ballDied = true;

//        private void OnGUI()
//        {
//            GUILayout.BeginArea(new Rect(12, 12, 430, 85), GUI.skin.box);
//            GUILayout.Label("Shooting Block Playtest");
//            GUILayout.Label(_status);
//            if (!_running && GUILayout.Button("Run all again")) StartCoroutine(RunCases());
//            GUILayout.EndArea();
//        }

//        private IEnumerator RunCases()
//        {
//            _running = true;
//            var cases = new (string Name, Func<Func<bool>> Arrange)[]
//            {
//                ("Wall consumes projectile", () => StopsAt(_wall)),
//                ("Border consumes projectile without killing ball", () => StopsAt(_border)),
//                ("Spike consumes projectile without killing ball", () => StopsAt(_spike)),
//                ("Breakable wall takes exactly one hit", ArrangeBreakable),
//                ("Bronze is collected and consumes projectile", () => CollectAt(2, 0)),
//                ("Out-of-order silver is skipped", () =>
//                {
//                    Place(_silver, 2, 0);
//                    return CollectAt(4, 0);
//                }),
//                ("Switch activates once and consumes projectile", ArrangeSwitch),
//                ("Solid toggle consumes projectile", () => ArrangeToggle(false)),
//                ("Open toggle passes projectile", () => ArrangeToggle(true)),
//                ("Shift block consumes projectile", () => StopsAt(_shift)),
//                ("Trigger records entry and passes projectile", () => ArrangeTrigger(false)),
//                ("Trigger unlocks on the last face and passes projectile", () => ArrangeTrigger(true)),
//                ("Portal preserves direction at its partner", () => ArrangeTransport(false)),
//                ("Pipe exits in partner's opening direction", () => ArrangeTransport(true)),
//                ("Pipe consumes projectile entering from the wrong side", () => StopsAt(_pipeRight)),
//                ("Pipe kills ball entering from the wrong side", ArrangeBallPipeDeath),
//                ("Pipe consumes projectile when partner's exit is blocked", ArrangeBlockedPipe),
//                ("Unpaired pipe consumes projectile", () => StopsAt(_pipeLeft)),
//                ("Reflector turns projectile north", () =>
//                {
//                    Place(_reflector, 2, 0);
//                    return CollectAt(2, 3);
//                }),
//                ("Wind cell pushes one cell then restores heading", () => ArrangeWind(false)),
//                ("Wind lane pushes one cell then restores heading", () => ArrangeWind(true)),
//                ("Laser beam consumes projectile without killing ball", ArrangeLaser)
//            };

//            int passed = 0;
//            foreach (var test in cases)
//            {
//                _status = test.Name;
//                _direction = Vector2Int.right;
//                _fired = false;
//                _alive = false;
//                _ballDied = false;
//                _expectBallDeath = false;
//                _firingBlock = Place(_shooter, 0, 0);
//                Func<bool> verify = test.Arrange();
//                yield return null;

//                _map.SaveRunState();
//                _ball.SetSpawn(_map.MapGrid, (Vector3Int)(-_direction * 2));
//                _ball.SetFacing(_direction);
//                _ball.Launch(_direction);

//                var physicsStep = new WaitForFixedUpdate();
//                for (float elapsed = 0f; elapsed < 1.14f; elapsed += Time.fixedDeltaTime)
//                {
//                    yield return physicsStep;
//                    if (_expectBallDeath && _ballDied) break;
//                    ProjectileController projectile = _firingBlock.GetComponentInChildren<ProjectileController>();
//                    _alive = projectile != null && projectile.isActiveAndEnabled;
//                    _fired |= _alive;
//                }

//                bool success = _expectBallDeath
//                    ? _ballDied && !_fired && verify()
//                    : _fired && !_ballDied && _ball.IsRunning && verify();
//                if (success)
//                {
//                    passed++;
//                    Debug.Log($"[Shooting Playtest] PASS {test.Name}");
//                }
//                else
//                {
//                    Debug.LogError($"[Shooting Playtest] FAIL {test.Name} (fired={_fired}, alive={_alive}, ballDied={_ballDied}, ballRunning={_ball.IsRunning}, bronzeCollected={_ball.Model.IsStarActive(2)})");
//                }

//                _ball.Stop();
//                _map.RestoreRunState();
//                foreach (GridObject instance in _objects) Destroy(instance.gameObject);
//                _objects.Clear();
//                yield return null;
//            }

//            _status = $"{passed}/{cases.Length} passed";
//            Debug.Log($"[Shooting Playtest] {_status}");
//            _running = false;
//            if (Application.isBatchMode) EditorApplication.Exit(passed == cases.Length ? 0 : 1);
//        }

//        private T Place<T>(T prefab, int x, int y) where T : GridObject
//        {
//            T instance = Instantiate(prefab, _tiles.transform);
//            instance.name = prefab.name;
//            instance.Initialize(_map, new Vector3Int(x, y, 0), false);
//            _objects.Add(instance);
//            return instance;
//        }

//        private Func<bool> StopsAt(GridObject obstacle)
//        {
//            Place(obstacle, 2, 0);
//            Place(_bronze, 4, 0);
//            return () => !_alive && _ball.Model.IsStarActive(1);
//        }

//        private Func<bool> CollectAt(int x, int y)
//        {
//            Place(_bronze, x, y);
//            return () => !_alive && _ball.Model.IsStarActive(2);
//        }

//        private Func<bool> ArrangeBreakable()
//        {
//            BreakableWallObject wall = Place(_breakable, 2, 0);
//            // This prefab takes two hits. It must still stand, then break on one more hit.
//            return () =>
//            {
//                if (_alive || !wall.IsSolid) return false;
//                wall.CreateMovement(BallMovement.Straight(Vector2Int.right));
//                return !wall.IsSolid;
//            };
//        }

//        private Func<bool> ArrangeSwitch()
//        {
//            SwitchObject button = Place(_switch, 2, 0);
//            ToggleBlockObject toggle = Place(_toggle, 3, 2);
//            toggle.switchIndex = button.index;
//            toggle.TrySetOn(false);
//            return () => !_alive && button.IsOn && !toggle.IsSolid;
//        }

//        private Func<bool> ArrangeToggle(bool open)
//        {
//            Place(_toggle, 2, 0).TrySetOn(open);
//            Place(_bronze, 4, 0);
//            return () => !_alive && _ball.Model.IsStarActive(open ? 2 : 1);
//        }

//        private Func<bool> ArrangeTrigger(bool unlock)
//        {
//            Trigger trigger = Place(_trigger, 2, 0);
//            Func<bool> collected = CollectAt(4, 0);
//            if (unlock)
//            {
//                trigger.RegisterEntry(Vector2Int.left);
//                trigger.RegisterEntry(Vector2Int.up);
//                trigger.RegisterEntry(Vector2Int.down);
//            }

//            Trigger.Sides expected = unlock ? Trigger.Sides.All : Trigger.Sides.Left;
//            return () => trigger.ActiveSides == expected && trigger.IsOpen == unlock && collected();
//        }

//        private Func<bool> ArrangeTransport(bool pipe)
//        {
//            Place(pipe ? _pipeLeft : _portal, 2, 0);
//            Place(pipe ? _pipeUp : _portal, 3, 3);
//            return pipe ? CollectAt(3, 5) : CollectAt(5, 3);
//        }

//        private Func<bool> ArrangeBallPipeDeath()
//        {
//            _expectBallDeath = true;
//            Place(_pipeRight, -1, 0);
//            Place(_pipeLeft, 3, 3);
//            return () => _ball.InteractionDirection == Vector2Int.right;
//        }

//        private Func<bool> ArrangeBlockedPipe()
//        {
//            Place(_pipeRight, 3, 3);
//            Place(_wall, 4, 3);
//            return StopsAt(_pipeLeft);
//        }

//        private Func<bool> ArrangeWind(bool fan)
//        {
//            _direction = Vector2Int.down;
//            if (fan) Place(_wind, -2, -2);
//            else Place(_windCell, 0, -2);
//            return CollectAt(1, -4);
//        }

//        private Func<bool> ArrangeLaser()
//        {
//            LaserObject emitter = Place(_laser, 2, -2);
//            emitter.direction = Vector2Int.up;
//            emitter.SetOn(false);
//            Physics2D.SyncTransforms();
//            Vector2 crossing = _map.MapGrid.CellToWorldCenter(new Vector3Int(2, 0, 0));
//            bool hasCrossingBeam = Array.Exists(emitter.GetComponentsInChildren<LaserBeam>(),
//                beam => beam.TryGetComponent(out Collider2D collider) && collider.OverlapPoint(crossing));
//            Place(_bronze, 4, 0);
//            return () => hasCrossingBeam && !_alive && _ball.Model.IsStarActive(1);
//        }
//    }
//}
//#endif