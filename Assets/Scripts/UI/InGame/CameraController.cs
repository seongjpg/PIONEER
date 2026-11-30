// 역할: 맵 칸 범위(MapGrid.CellBounds)에 맞춰 카메라 위치·각도·크기를 정하고, 드래그로 이동·핀치로 확대·축소한다.
// 의존: InGameInputRouter(팬·핀치 구독), Camera(Orthographic), MapGrid(Objects)
// 비고: MapLoader가 맵을 불러올 때 FocusOn으로 초기 위치를 정한다. 맵 전체가 보이는 크기가 최대 축소이며, 각도는 MapEntry가 덮어쓰지 않으면 InGame 카메라의 처음 각도를 쓴다.
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵 맞춤과 팬·줌
    public class CameraController : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private InGameInputRouter _inputRouter;
        [SerializeField] private float _fitPadding = 0.5f;
        [SerializeField] private float _minZoomRatio = 0.4f;
        [SerializeField] private float _gridPlaneZ = 0f;
        [SerializeField] private float _distance = 20f;
        [SerializeField] private float _minPlaneFacing = 0.1f;

        private Quaternion _defaultRotation;
        private Bounds _mapBounds;
        private float _fitSize;

        public Camera Camera => _camera;
        public float FitSize => _fitSize;
        public float MinOrthographicSize => _fitSize * _minZoomRatio;
        public float MaxOrthographicSize => _fitSize;

        // InGame 씬에 둔 카메라 각도를 기본 각도로 기억한다
        private void Awake()
        {
            _defaultRotation = _camera.transform.rotation;
        }

        // 팬·핀치 이벤트 구독
        private void OnEnable()
        {
            _inputRouter.MapPanned += HandlePanned;
            _inputRouter.Pinched += HandlePinched;
        }

        // 팬·핀치 이벤트 구독 해제
        private void OnDisable()
        {
            _inputRouter.MapPanned -= HandlePanned;
            _inputRouter.Pinched -= HandlePinched;
        }

        // 맵의 칸 범위와 각도(null이면 기본 각도)로 카메라를 맞춘다
        public void FocusOn(MapGrid mapGrid, Quaternion? rotation)
        {
            ApplyRotation(rotation ?? _defaultRotation);
            FocusOn(mapGrid.GetWorldBounds());
        }

        // 현재 각도를 유지한 채 맵 영역에 맞춰 위치와 크기를 정한다
        public void FocusOn(Bounds mapBounds)
        {
            _mapBounds = mapBounds;

            // 격자 평면 위 맵 네 꼭짓점을 카메라 기준 방향으로 돌려, 화면에서 차지하는 반폭·반높이와 깊이 차를 구한다
            Vector3 center = new Vector3(mapBounds.center.x, mapBounds.center.y, _gridPlaneZ);
            Quaternion toCamera = Quaternion.Inverse(_camera.transform.rotation);
            float halfWidth = 0f;
            float halfHeight = 0f;
            float maxDepth = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -mapBounds.extents.x : mapBounds.extents.x;
                float y = (i & 2) == 0 ? -mapBounds.extents.y : mapBounds.extents.y;
                Vector3 local = toCamera * new Vector3(x, y, 0f);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(local.x));
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(local.y));
                maxDepth = Mathf.Max(maxDepth, Mathf.Abs(local.z));
            }

            _fitSize = Mathf.Max(halfHeight + _fitPadding, (halfWidth + _fitPadding) / _camera.aspect);
            _camera.orthographicSize = _fitSize;

            // 기울어진 각도에서도 가까운 맵 모서리가 Near Clip에 잘리지 않을 만큼 물러난다
            float distance = Mathf.Max(_distance, maxDepth + _camera.nearClipPlane);
            if (distance + maxDepth > _camera.farClipPlane)
            {
                Debug.LogWarning($"[CameraController] 맵 끝이 Far Clip({_camera.farClipPlane})을 넘습니다. 필요 거리 {distance + maxDepth:0.0}", this);
            }
            _camera.transform.position = center - _camera.transform.forward * distance;
        }

        // 화면 좌표를 그리드 위의 월드 좌표로 바꾼다
        public Vector3 ScreenToWorld(Vector2 screenPosition)
        {
            Ray ray = _camera.ScreenPointToRay(new Vector3(screenPosition.x, screenPosition.y, 0f));
            Plane gridPlane = new Plane(Vector3.back, new Vector3(0f, 0f, _gridPlaneZ));
            gridPlane.Raycast(ray, out float enter);

            Vector3 world = ray.GetPoint(enter);
            world.z = _gridPlaneZ; // 부동소수 오차로 칸 좌표의 z가 어긋나지 않게 평면 값으로 고정
            return world;
        }

        // 월드 좌표를 화면 좌표로 바꾼다 (맵 위에 띄우는 UI 위치용)
        public Vector2 WorldToScreen(Vector3 worldPosition)
        {
            return _camera.WorldToScreenPoint(worldPosition);
        }

        // 격자 평면을 바라보지 않는 각도(옆·뒤를 보는 각도)는 기본 각도로 대신한다
        private void ApplyRotation(Quaternion rotation)
        {
            if (Vector3.Dot(rotation * Vector3.forward, Vector3.forward) < _minPlaneFacing)
            {
                Debug.LogWarning($"[CameraController] 각도 {rotation.eulerAngles}는 격자 평면을 바라보지 않아 기본 각도를 사용합니다.", this);
                rotation = _defaultRotation;
            }
            _camera.transform.rotation = rotation;
        }

        // 드래그 이동량만큼 카메라를 옮긴다 (손가락을 따라 맵이 움직이도록 반대로 이동)
        private void HandlePanned(Vector2 screenDelta)
        {
            Vector2 screenCenter = ScreenCenter();
            Vector3 worldDelta = ScreenToWorld(screenCenter + screenDelta) - ScreenToWorld(screenCenter);
            _camera.transform.position -= worldDelta;
            ClampToBounds();
        }

        // 핀치 배율과 중심점으로 확대·축소한다 (중심점 아래의 맵 위치를 유지, 맵 전체가 보이는 크기보다 멀어지지 않음)
        private void HandlePinched(float scaleFactor, Vector2 screenCenter)
        {
            if (scaleFactor <= 0f || _fitSize <= 0f) return;

            Vector3 before = ScreenToWorld(screenCenter);
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize / scaleFactor,
                MinOrthographicSize, MaxOrthographicSize);
            Vector3 after = ScreenToWorld(screenCenter);
            _camera.transform.position += before - after;
            ClampToBounds();
        }

        // 화면 중앙이 바라보는 격자 위 지점이 맵 밖으로 벗어나지 않게 제한한다
        private void ClampToBounds()
        {
            Vector3 focus = ScreenToWorld(ScreenCenter());
            Vector3 clamped = focus;
            clamped.x = Mathf.Clamp(clamped.x, _mapBounds.min.x, _mapBounds.max.x);
            clamped.y = Mathf.Clamp(clamped.y, _mapBounds.min.y, _mapBounds.max.y);
            _camera.transform.position += clamped - focus;
        }

        // 카메라가 그리는 화면 영역의 중앙 좌표
        private Vector2 ScreenCenter()
        {
            return _camera.pixelRect.center;
        }
    }
}