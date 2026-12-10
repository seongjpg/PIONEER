using System.Collections.Generic;
using Pioneer.Ball;
using Pioneer.Sound;
using UnityEngine;

namespace Pioneer.Objects
{
    public class LaserObject : GridObject
    {
        private static readonly int FadeRange = Shader.PropertyToID("_FadeRange");
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex");

        public int switchIndex = 0;
        public Vector2Int direction = Vector2Int.right;
        public GameObject beamPrefab;
        [Tooltip("OFF이면 빔을 발사하고 ON이면 소등합니다.")]
        public bool isOn;
        [SerializeField, Tooltip("스위치가 OFF일 때 소등하고 ON일 때 발사합니다.")]
        private bool _reverse;

        private readonly List<GameObject> _beams = new List<GameObject>();
        private readonly List<GridObject> _obstacles = new List<GridObject>();
        private bool _savedIsOn;

        public bool IsOn => isOn;
        public override bool IsSolid => true;
        internal Vector3? BeamContactPoint { get; private set; }
        internal SpriteRenderer BeamEndFade { get; private set; }

        private ObjectSound _objectSound;

        private void Awake()
        {
            _objectSound = GetComponent<ObjectSound>();
        }

        private void FixedUpdate()
        {
            RefreshBeam();
        }

        public void SetOn(bool value)
        {
            isOn = value;
            RefreshBeam();
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (!(sender is SwitchObject sw) || sw.index != switchIndex) return;

            bool nextOn = sw.IsOn != _reverse;
            bool startsFiring = isOn && !nextOn;
            SetOn(nextOn);
            if (startsFiring) _objectSound?.PlayInteractionSound();
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            return BallMovement.Straight(current.Direction * -1);
        }

        // 런 시작 전 켜짐 여부를 저장한다
        public override void SaveRunState()
        {
            _savedIsOn = isOn;
        }

        // 런 종료 후 저장한 켜짐 여부로 되돌린다
        public override void RestoreRunState()
        {
            SetOn(_savedIsOn);
        }

        public void RefreshBeam()
        {
            Vector3Int step = (Vector3Int)direction;
            float angle = 0f;
            if (direction == Vector2Int.up) angle = 90f;
            else if (direction == Vector2Int.left) angle = 180f;
            else if (direction == Vector2Int.down) angle = 270f;
            transform.eulerAngles = new Vector3(0f, 0f, angle);
            int freeCells = 0;
            BeamContactPoint = null;

            bool firing = !isOn && Map && Mathf.Abs(step.x) + Mathf.Abs(step.y) == 1;
            if (firing)
            {
                BoundsInt bounds = Map.MapGrid.CellBounds;
                if (step.x > 0) freeCells = bounds.xMax - Cell.x - 1;
                else if (step.x < 0) freeCells = Cell.x - bounds.xMin;
                else if (step.y > 0) freeCells = bounds.yMax - Cell.y - 1;
                else freeCells = Cell.y - bounds.yMin;
                freeCells = Mathf.Max(0, freeCells);

                Map.GetComponentsInChildren(false, _obstacles);
                foreach (GridObject other in _obstacles)
                {
                    if (!other.BlocksLaser) continue;
                    Vector3Int offset = other.Cell - Cell;
                    if (offset.z != 0) continue;
                    if (step.x != 0 && offset.y != 0) continue;
                    if (step.y != 0 && offset.x != 0) continue;

                    int distance = offset.x * step.x + offset.y * step.y;
                    if (distance <= 0 || distance > freeCells) continue;
                    freeCells = distance - 1;
                    BeamContactPoint = transform.TransformPoint(Vector3.right * (freeCells + 0.5f));
                }
            }

            while (_beams.Count < freeCells)
            {
                // Floor Glow가 OnEnable에서 셀을 읽으므로 최종 위치에 생성한다.
                Vector3 position = transform.TransformPoint(Vector3.right * (_beams.Count + 1));
                Quaternion rotation = transform.rotation * beamPrefab.transform.localRotation;
                GameObject beam = Instantiate(beamPrefab, position, rotation, transform);
                _beams.Add(beam);
            }

            while (_beams.Count > freeCells)
            {
                int last = _beams.Count - 1;
                GameObject beam = _beams[last];
                // Destroy는 프레임 끝에 처리되므로 판정을 먼저 끈다.
                beam.SetActive(false);
                Destroy(beam);
                _beams.RemoveAt(last);
            }

            RefreshEndFade(firing && !BeamContactPoint.HasValue, freeCells + 0.5f);
        }

        private void RefreshEndFade(bool visible, float boundary)
        {
            if (!visible)
            {
                if (BeamEndFade) BeamEndFade.enabled = false;
                return;
            }

            if (!BeamEndFade)
            {
                if (!beamPrefab || !beamPrefab.TryGetComponent<LaserBeam>(out var template) ||
                    !template.EndFadePrefab || !template.EndFadePrefab.sprite) return;

                BeamEndFade = Instantiate(template.EndFadePrefab, transform, false);
                Sprite sprite = BeamEndFade.sprite;
                Bounds bounds = sprite.bounds;
                var properties = new MaterialPropertyBlock();
                BeamEndFade.GetPropertyBlock(properties);
                properties.SetTexture(MainTexture, sprite.texture);
                properties.SetVector(FadeRange, new Vector4(bounds.min.x, 1f / bounds.size.x, 0f, 0f));
                BeamEndFade.SetPropertyBlock(properties);
            }

            var fadeTransform = BeamEndFade.transform;
            Vector3 position = fadeTransform.localPosition;
            position.x = boundary - BeamEndFade.sprite.bounds.min.x * fadeTransform.localScale.x;
            fadeTransform.localPosition = position;
            BeamEndFade.enabled = true;
        }
    }
}

// 이전 구현: 빔 하나를 늘리는 방식
/*
using Pioneer.Ball;
using UnityEngine;

namespace Pioneer.Objects
{
    public class LaserObject : GridObject
    {
        public int switchIndex = 0;
        public Vector2Int direction = Vector2Int.right;
        public SpriteRenderer beamRenderer;
        public BoxCollider2D beamCollider;
        public bool isOn = true;

        public bool IsOn => isOn;
        public override bool IsSolid => true;

        private void FixedUpdate()
        {
            RefreshBeam();
        }

        public void SetOn(bool value)
        {
            isOn = value;
            RefreshBeam();
        }

        public override void ReceiveSignal(GridObject sender)
        {
            if (sender is SwitchObject sw && sw.index == switchIndex) SetOn(sw.IsOn);
        }

        public override BallMovement CreateMovement(BallMovement current)
        {
            return BallMovement.Straight(current.Direction * -1);
        }

        public void RefreshBeam()
        {
            Vector3Int step = (Vector3Int)direction;
            float angle = 0f;
            if (direction == Vector2Int.up) angle = 90f;
            else if (direction == Vector2Int.left) angle = 180f;
            else if (direction == Vector2Int.down) angle = 270f;
            transform.eulerAngles = new Vector3(0f, 0f, angle);
            int freeCells = 0;

            if (isOn)
            {
                BoundsInt bounds = Map.MapGrid.CellBounds;
                if (step.x > 0) freeCells = bounds.xMax - Cell.x - 1;
                else if (step.x < 0) freeCells = Cell.x - bounds.xMin;
                else if (step.y > 0) freeCells = bounds.yMax - Cell.y - 1;
                else freeCells = Cell.y - bounds.yMin;

                foreach (GridObject other in Map.GetComponentsInChildren<GridObject>())
                {
                    if (!other.IsSolid) continue;
                    Vector3Int offset = other.Cell - Cell;
                    if (offset.z != 0) continue;
                    if (step.x != 0 && offset.y != 0) continue;
                    if (step.y != 0 && offset.x != 0) continue;

                    int distance = offset.x * step.x + offset.y * step.y;
                    if (distance > 0) freeCells = Mathf.Min(freeCells, distance - 1);
                }
            }

            bool hasBeam = freeCells > 0;
            beamRenderer.enabled = hasBeam;
            beamCollider.enabled = hasBeam;
            if (!hasBeam) return;

            Transform beam = beamRenderer.transform;
            beam.localPosition = Vector3.right * ((freeCells + 1) * 0.5f);
            Vector3 scale = beam.localScale;
            scale.x = freeCells / beamRenderer.sprite.bounds.size.x;
            beam.localScale = scale;
        }
    }
}

*/
