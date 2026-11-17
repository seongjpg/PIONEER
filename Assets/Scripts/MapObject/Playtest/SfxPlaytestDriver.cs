#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Test
{
    public sealed class SfxPlaytestDriver : MonoBehaviour
    {
        [SerializeField] private MapRoot _map;
        [SerializeField] private Tilemap _tiles;
        [SerializeField] private BallController _ball;
        [SerializeField] private GridObject _spike;
        [SerializeField] private GridObject _wind;
        [SerializeField] private GridObject _windCell;
        [SerializeField] private GridObject _portal;
        [SerializeField] private GridObject _pipeLeft;
        [SerializeField] private GridObject _pipeRight;
        [SerializeField] private GridObject _switch;
        [SerializeField] private GridObject _toggle;
        [SerializeField] private GridObject _shift;
        [SerializeField] private GridObject _laser;
        [SerializeField] private GridObject _shooter;
        [SerializeField] private GridObject _wall;

        private sealed class SoundCheck
        {
            public string Label;
            public AudioSource Source;
            public int Expected;
            public int Starts;
            public bool Playing;
        }

        private readonly List<GridObject> _objects = new List<GridObject>();
        private readonly List<SoundCheck> _sounds = new List<SoundCheck>();
        private (string Name, Func<Func<bool>> Arrange)[] _cases;
        private Coroutine _run;
        private Vector3Int _spawn;
        private Vector2Int _direction;
        private int _selected;
        private string _status = "Choose a case or run all.";
        private bool _died;
        private bool _sawProjectile;
        private ShootingBlockObject _firingBlock;
        private float _furthestX;
        private float _furthestY;

        private void Start()
        {
            _cases = new (string, Func<Func<bool>>)[]
            {
                ("Spike contact", () =>
                {
                    Place(_spike, 0, 0, 1);
                    return () => _died;
                }),
                ("Fan pushes across a lane", () => ArrangeFan(false)),
                ("Fan cannot push along its lane", () => ArrangeFan(true)),
                ("Wind cell pushes sideways", () => ArrangeWindCell(false)),
                ("Wind cell blocked", () => ArrangeWindCell(true)),
                ("Portal transfers once at the entrance", () => ArrangePortal(true)),
                ("Portal without a partner", () => ArrangePortal(false)),
                ("Pipe accepts the correct direction", () => ArrangePipe(true)),
                ("Pipe rejects the wrong direction", () => ArrangePipe(false)),
                ("Switch opens toggle, moves shift and extinguishes laser", () => ArrangeSwitch(false)),
                ("Unchanged toggle, blocked shift, already-extinguished laser", () => ArrangeSwitch(true)),
                ("Laser starts OFF and firing without sound", () =>
                {
                    Place(_laser, 0, 3, 0);
                    return () => _furthestX > 0;
                }),
                ("Laser beam kills and plays death sound", ArrangeLaserDeath),
                ("Shooting block fires", () =>
                {
                    _firingBlock = (ShootingBlockObject)Place(_shooter, 0, 0, 1);
                    return () => _sawProjectile;
                }),
            };
            _ball.Died += OnBallDied;
            ResetBall();
        }

        private void OnDestroy()
        {
            if (_ball != null) _ball.Died -= OnBallDied;
        }

        private void OnBallDied() => _died = true;

        private void OnGUI()
        {
            if (_cases == null) return;
            Matrix4x4 originalMatrix = GUI.matrix;
            float scale = Mathf.Max(1f, Screen.width / 800f);
            GUI.matrix = originalMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(Screen.width / scale - 24, 450), 130), GUI.skin.box);
            GUILayout.Label("PIONEER • Prefab SFX Playtest");
            GUILayout.Label($"{_selected + 1}/{_cases.Length}  {_cases[_selected].Name}");
            GUILayout.BeginHorizontal();
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _run == null;
            if (GUILayout.Button("Previous")) _selected = (_selected + _cases.Length - 1) % _cases.Length;
            if (GUILayout.Button("Next")) _selected = (_selected + 1) % _cases.Length;
            if (GUILayout.Button("Run case")) _run = StartCoroutine(RunCases(_selected, 1));
            if (GUILayout.Button("Run all")) _run = StartCoroutine(RunCases(0, _cases.Length));
            GUI.enabled = wasEnabled;
            GUILayout.EndHorizontal();
            GUILayout.Label(_status);
            GUILayout.EndArea();
            GUI.matrix = originalMatrix;
        }

        private IEnumerator RunCases(int start, int count)
        {
            int passed = 0;
            for (int index = start; index < start + count; index++)
            {
                _selected = index;
                _status = $"Running: {_cases[index].Name}";
                ResetBall();
                Func<bool> reached = _cases[index].Arrange();
                _ball.SetSpawn(_map.MapGrid, _spawn);
                _ball.SetFacing(_direction);

                yield return ObserveFor(0.2f);
                bool quietAtStart = _sounds.TrueForAll(sound => sound.Starts == 0);
                _map.SaveRunState();
                _ball.Launch(_direction);
                yield return ObserveFor(2.0f);
                bool reachedOutcome = reached();
                int[] startsBeforeRestore = _sounds.ConvertAll(sound => sound.Starts).ToArray();
                _ball.Stop();
                _map.RestoreRunState();
                yield return ObserveFor(0.25f);

                bool quietOnRestore = true;
                for (int i = 0; i < _sounds.Count; i++)
                    quietOnRestore &= _sounds[i].Starts == startsBeforeRestore[i];

                bool soundsMatched = _sounds.TrueForAll(sound => sound.Source != null && sound.Starts == sound.Expected);
                bool success = quietAtStart && reachedOutcome && quietOnRestore && soundsMatched;
                if (success) passed++;
                string audio = string.Join(", ", _sounds.ConvertAll(sound =>
                    sound.Source == null ? $"{sound.Label}: missing AudioSource" : $"{sound.Label} {sound.Starts}/{sound.Expected}"));
                string report = $"[SFX Playtest] {(success ? "PASS" : "FAIL")} {_cases[index].Name} " +
                    $"(observed/expected: {audio}; outcome={reachedOutcome}; " +
                    $"quiet at start={quietAtStart}; quiet on restore={quietOnRestore})";
                if (success) Debug.Log(report);
                else Debug.LogError(report);

                foreach (GridObject instance in _objects) Destroy(instance.gameObject);
                _objects.Clear();
                _sounds.Clear();
                yield return null;
            }

            _status = $"{passed}/{count} passed. See Unity Console for details.";
            Debug.Log($"[SFX Playtest] {_status}");
            _run = null;
        }

        private IEnumerator ObserveFor(float seconds)
        {
            float finish = Time.time + seconds;
            while (Time.time < finish)
            {
                foreach (SoundCheck sound in _sounds)
                {
                    bool playing = sound.Source != null && sound.Source.isPlaying;
                    if (playing && !sound.Playing) sound.Starts++;
                    sound.Playing = playing;
                }
                if (_firingBlock != null && _firingBlock.GetComponentInChildren<ProjectileController>() != null)
                    _sawProjectile = true;
                Vector3 ballPosition = _ball.transform.position;
                _furthestX = Mathf.Max(_furthestX, ballPosition.x);
                _furthestY = Mathf.Max(_furthestY, ballPosition.y);
                yield return null;
            }
        }

        private void ResetBall()
        {
            _spawn = new Vector3Int(-4, 0, 0);
            _direction = Vector2Int.right;
            _died = false;
            _sawProjectile = false;
            _firingBlock = null;
            _furthestX = float.NegativeInfinity;
            _furthestY = float.NegativeInfinity;
            _ball.SetSpawn(_map.MapGrid, _spawn);
            _ball.SetFacing(_direction);
            _ball.Stop();
        }

        private GridObject Place(GridObject prefab, int x, int y, int expectedStarts = -1)
        {
            GridObject instance = Instantiate(prefab, _tiles.transform);
            instance.name = prefab.name;
            instance.Initialize(_map, new Vector3Int(x, y, 0), false);
            _objects.Add(instance);
            if (expectedStarts >= 0) WatchSound(instance, $"{prefab.name} at ({x}, {y})", expectedStarts);
            return instance;
        }

        private void WatchSound(Component target, string label, int expectedStarts)
        {
            _sounds.Add(new SoundCheck
            {
                Label = label,
                Source = target.GetComponent<AudioSource>(),
                Expected = expectedStarts,
            });
        }

        private Func<bool> ArrangeLaserDeath()
        {
            LaserObject laser = (LaserObject)Place(_laser, -3, 0, 0);
            laser.RefreshBeam();
            _spawn = new Vector3Int(0, 4, 0);
            _direction = Vector2Int.down;
            float crossingX = _map.MapGrid.CellToWorldCenter(Vector3Int.zero).x;
            LaserBeam[] beams = laser.GetComponentsInChildren<LaserBeam>();
            bool hasCrossingBeam = false;
            foreach (LaserBeam beam in beams)
            {
                bool crossing = Mathf.Abs(beam.transform.position.x - crossingX) < 0.1f;
                hasCrossingBeam |= crossing;
                WatchSound(beam, $"Beam at x={beam.transform.position.x:0.0}", crossing ? 1 : 0);
            }
            return () => hasCrossingBeam && _died;
        }

        private Func<bool> ArrangeFan(bool parallel)
        {
            Place(_wind, -3, 0, parallel ? 0 : 1);
            if (parallel)
            {
                _spawn = new Vector3Int(-1, 0, 0);
                return () => _furthestX > 2;
            }

            _spawn = new Vector3Int(0, 4, 0);
            _direction = Vector2Int.down;
            return () => _furthestX > 1.2f;
        }

        private Func<bool> ArrangeWindCell(bool blocked)
        {
            _spawn = new Vector3Int(0, 4, 0);
            _direction = Vector2Int.down;
            Place(_windCell, 0, 0, blocked ? 0 : 1);
            if (blocked) Place(_wall, 1, 0);
            return blocked
                ? () => _ball.transform.position.y < 0 && _furthestX < 0.8f
                : () => _furthestX > 1.2f;
        }

        private Func<bool> ArrangePortal(bool paired)
        {
            Place(_portal, 0, 0, paired ? 1 : 0);
            if (paired) Place(_portal, 2, 3, 0);
            return paired ? () => _furthestY > 3f : () => _ball.InteractionDirection == Vector2Int.left;
        }

        private Func<bool> ArrangePipe(bool correctEntry)
        {
            Place(correctEntry ? _pipeLeft : _pipeRight, 0, 0, correctEntry ? 1 : 0);
            Place(_pipeRight, 2, 3, 0);
            return correctEntry ? () => _furthestY > 3f : () => _ball.InteractionDirection == Vector2Int.left;
        }

        private Func<bool> ArrangeSwitch(bool blocked)
        {
            SwitchObject button = (SwitchObject)Place(_switch, 0, 0, 1);
            ToggleBlockObject toggle = (ToggleBlockObject)Place(_toggle, 2, -2, blocked ? 0 : 1);
            ShiftBlockObject shift = (ShiftBlockObject)Place(_shift, 0, -4, blocked ? 0 : 1);
            LaserObject laser = (LaserObject)Place(_laser, 0, 3, 0);
            if (blocked)
            {
                Place(_wall, 0, -3);
                toggle._isOn = true;
                toggle.TrySetOn(true);
                laser.SetOn(true);
            }
            return () => button.IsOn && toggle.IsOn && laser.IsOn &&
                shift.Cell.y == (blocked ? -4 : -3);
        }
    }
}
#endif
