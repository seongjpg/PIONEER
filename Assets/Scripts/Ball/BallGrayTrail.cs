using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pioneer.Ball
{
    [DisallowMultipleComponent, RequireComponent(typeof(BallController))]
    public sealed class BallGrayTrail : MonoBehaviour
    {
        [Tooltip("Visible trail length in board units.")]
        [Range(.3f, 3f), SerializeField] private float _length = 1.8f;
        [Tooltip("Constant line width in board units.")]
        [Range(.04f, .25f), SerializeField] private float _width = .12f;
        [Range(0f, 1f), SerializeField] private float _gray = .78f;
        [Range(0f, 1f), SerializeField] private float _opacity = .82f;
        [SerializeField] private Material _material;

        // Adjacent points are corners of the actual route, oldest first.
        private readonly List<Vector2> _corners = new List<Vector2>(4);
        private BallController _ball;
        private LineRenderer _line;
        private Vector3 _modelOffset;
        private Vector2Int _direction;
        private bool _styleDirty = true;

        private void Awake()
        {
            _ball = GetComponent<BallController>();
            var model = GetComponentInChildren<MeshRenderer>();
            if (model) _modelOffset = model.bounds.center - transform.position;
            _modelOffset.z = Mathf.Min(_modelOffset.z, -.12f);

            var ribbon = new GameObject("Gray trail");
            ribbon.layer = gameObject.layer;
            ribbon.transform.SetParent(transform, false);
            _line = ribbon.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.sharedMaterial = _material;
            _line.alignment = LineAlignment.View;
            _line.numCornerVertices = 2;
            _line.numCapVertices = 0;
            _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.sortingOrder = 2;
            _line.positionCount = 0;
        }

        private void OnValidate() => _styleDirty = true;

        private void OnEnable()
        {
            _ball.StepStarted += RecordDirection;
            _ball.PathReset += ClearTrail;
            _ball.Model.Died += ClearTrail;
            _ball.Model.Cleared += ClearTrail;
        }

        private void OnDisable()
        {
            _ball.StepStarted -= RecordDirection;
            _ball.PathReset -= ClearTrail;
            _ball.Model.Died -= ClearTrail;
            _ball.Model.Cleared -= ClearTrail;
            ClearTrail();
        }

        private void RecordDirection(Vector2 position, Vector2Int direction)
        {
            if (direction == _direction) return;
            // At a U-turn the incoming ribbon would lie ahead of the departing ball.
            if (_direction == -direction) _corners.Clear();
            _direction = direction;
            _corners.Add(position);
        }

        private void LateUpdate()
        {
            if (_styleDirty)
            {
                _line.startWidth = _width;
                _line.endWidth = _width;
                _line.startColor = new Color(_gray, _gray, _gray, _opacity);
                _line.endColor = new Color(_gray, _gray, _gray, 0f);
                _styleDirty = false;
            }

            if (_corners.Count == 0) return;
            Vector2 corner = _corners[_corners.Count - 1];
            Vector2 forward = ((Vector2)_direction).normalized;
            // Interpolation can still show the previous leg on the first frame of a turn.
            float progress = Mathf.Max(0f, Vector2.Dot((Vector2)transform.position - corner, forward));
            Vector2 point = corner + forward * progress;
            float remaining = _length;
            _line.positionCount = _corners.Count + 1;
            _line.SetPosition(0, VisualPoint(point));
            int count = 1;
            for (int i = _corners.Count - 1; i >= 0; i--)
            {
                Vector2 toCorner = _corners[i] - point;
                float distance = toCorner.magnitude;
                if (distance < .0001f) continue;
                float step = Mathf.Min(remaining, distance);
                point += toCorner * (step / distance);
                _line.SetPosition(count++, VisualPoint(point));
                remaining -= step;
                if (remaining <= 0f)
                {
                    if (i > 0) _corners.RemoveRange(0, i);
                    break;
                }
            }
            _line.positionCount = count;
        }

        private Vector3 VisualPoint(Vector2 point)
        {
            return new Vector3(point.x, point.y, transform.position.z) + _modelOffset;
        }

        private void ClearTrail()
        {
            _direction = Vector2Int.zero;
            _corners.Clear();
            _line.positionCount = 0;
        }
    }
}
