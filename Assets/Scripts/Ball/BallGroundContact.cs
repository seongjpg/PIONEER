using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.Ball
{
    [DisallowMultipleComponent, RequireComponent(typeof(BallController))]
    public sealed class BallGroundContact : MonoBehaviour
    {
        [Header("Contact Shadow")]
        [Range(0f, 1f)] [SerializeField] private float _shadowStrength = .72f;

        [Header("Wall and Reflector")]
        [Tooltip("Opacity of the contact crease and displaced grains.")]
        [Range(0f, 1f)] [SerializeField] private float _contactStrength = .95f;

        [Header("Artwork")]
        [SerializeField] private Sprite _shadowSprite;
        [SerializeField] private Sprite _contactSprite;

        private struct Stamp
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public Vector3 Drift;
            public Vector2 Size;
            public float Strength;
            public float Age;
            public float Lifetime;
        }

        private readonly Stamp[] _stamps = new Stamp[16];
        private int _nextStamp;
        private BallController _ball;
        private SpriteRenderer _shadow;

        private void Awake()
        {
            _ball = GetComponent<BallController>();
            _shadow = CreateRenderer("Contact shadow", 1);
            _shadow.sprite = _shadowSprite;
            _shadow.transform.localPosition = new Vector3(.055f, -.045f, -.018f);
            _shadow.transform.localScale = new Vector3(.98f, .78f, 1f);
        }

        private void OnEnable()
        {
            _ball.PathReset += ClearStamps;
            _ball.TurnedAtContact += ShowContact;
            _ball.Model.Died += ClearStamps;
            _ball.Model.Cleared += ClearStamps;
            _shadow.enabled = !_ball.IsDying;
        }

        private void OnDisable()
        {
            _ball.PathReset -= ClearStamps;
            _ball.TurnedAtContact -= ShowContact;
            _ball.Model.Died -= ClearStamps;
            _ball.Model.Cleared -= ClearStamps;
            ClearStamps();
            _shadow.enabled = false;
        }

        private SpriteRenderer CreateRenderer(string label, int order)
        {
            var part = new GameObject(label);
            part.layer = gameObject.layer;
            part.transform.SetParent(transform, false);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private void ShowContact(GridObject surface, Vector2Int incoming, Vector2Int outgoing)
        {
            if (surface is ShootingBlockObject shooter && shooter.HasFixedFiringDirection) return;
            Vector3 point = transform.position;
            Vector2 approach = incoming;
            if (outgoing == -incoming && surface.IsSolid)
            {
                // The ball has already snapped back. Mark the near face of the collider it actually struck.
                Vector2 face = surface.TryGetComponent(out Collider2D collider)
                    ? collider.ClosestPoint((Vector2)point)
                    : (Vector2)((point + surface.transform.position) * .5f);
                Vector3 contact = new Vector3(face.x, face.y, point.z - .13f);
                PlaceContact(contact - (Vector3)approach * .19f, approach,
                    new Vector2(.79f, .78f), .25f, -(Vector3)approach * .09f);
            }
            else if (surface is Rotate90Object || surface is RotateReflector)
            {
                // The diagonal's normal bisects the incoming and reversed outgoing directions.
                Vector2 normal = (approach - (Vector2)outgoing).normalized;
                PlaceContact(point - (Vector3)normal * .10f + Vector3.back * .12f, normal,
                    new Vector2(.57f, .65f), .22f, -(Vector3)normal * .055f);
            }
        }

        private void LateUpdate()
        {
            _shadow.enabled = !_ball.IsDying && _shadowStrength > 0f;
            _shadow.color = new Color(1f, 1f, 1f, _shadowStrength);
            float delta = _ball.IsMotionPaused ? 0f : Time.deltaTime;
            for (int i = 0; i < _stamps.Length; i++)
            {
                ref Stamp stamp = ref _stamps[i];
                if (!stamp.Renderer || !stamp.Renderer.enabled) continue;
                float t = Mathf.Clamp01(stamp.Age / stamp.Lifetime);
                if (t >= 1f)
                {
                    stamp.Renderer.enabled = false;
                    continue;
                }
                float spread = 1f - (1f - t) * (1f - t);
                stamp.Renderer.transform.position = stamp.Position + stamp.Drift * spread;
                Vector2 size = stamp.Size * Mathf.Lerp(.85f, 1.12f, spread);
                stamp.Renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
                float alpha = stamp.Strength * (1f - Mathf.SmoothStep(0f, 1f, t));
                stamp.Renderer.color = new Color(1f, 1f, 1f, alpha);
                stamp.Age += delta;
            }
        }

        private void PlaceContact(Vector3 position, Vector2 direction, Vector2 size, float lifetime, Vector3 drift)
        {
            if (!_contactSprite || _contactStrength <= 0f) return;
            ref Stamp stamp = ref _stamps[_nextStamp];
            _nextStamp = (_nextStamp + 1) % _stamps.Length;
            if (!stamp.Renderer) stamp.Renderer = CreateRenderer("Contact mark", 0);
            stamp.Renderer.sprite = _contactSprite;
            stamp.Renderer.enabled = true;
            stamp.Position = position;
            stamp.Drift = drift;
            stamp.Size = size;
            stamp.Strength = _contactStrength;
            stamp.Age = 0f;
            stamp.Lifetime = lifetime;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            stamp.Renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        }

        private void ClearStamps()
        {
            _nextStamp = 0;
            for (int i = 0; i < _stamps.Length; i++)
                if (_stamps[i].Renderer) _stamps[i].Renderer.enabled = false;
        }
    }
}
