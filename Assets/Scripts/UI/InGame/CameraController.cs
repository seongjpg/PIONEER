// 역할: 맵 전체가 보이도록 카메라를 맞추고, 드래그로 이동·핀치로 확대·축소한다.
// 의존: InGameInputRouter(팬·핀치 구독), Camera(Orthographic)
// 비고: MapLoader가 맵을 불러올 때 FocusOn으로 초기 위치를 정하며, 확대 범위는 맵 맞춤 크기 대비 비율이다.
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
        [SerializeField] private float _maxZoomRatio = 1.2f;

        private Bounds _mapBounds;
        private float _fitSize;

        public Camera Camera => _camera;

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

        // 맵 영역에 맞춰 위치와 크기를 정한다
        public void FocusOn(Bounds mapBounds)
        {
            _mapBounds = mapBounds;

            float halfHeight = mapBounds.extents.y + _fitPadding;
            float halfWidthAsHeight = (mapBounds.extents.x + _fitPadding) / _camera.aspect;
            _fitSize = Mathf.Max(halfHeight, halfWidthAsHeight);
            _camera.orthographicSize = _fitSize;

            Vector3 center = mapBounds.center;
            _camera.transform.position = new Vector3(center.x, center.y, _camera.transform.position.z);
        }

        // 화면 좌표를 월드 좌표로 바꾼다
        public Vector3 ScreenToWorld(Vector2 screenPosition)
        {
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            world.z = 0f;
            return world;
        }

        // 드래그 이동량만큼 카메라를 옮긴다 (손가락을 따라 맵이 움직이도록 반대로 이동)
        private void HandlePanned(Vector2 screenDelta)
        {
            float unitsPerPixel = 2f * _camera.orthographicSize / Screen.height;
            _camera.transform.position -= new Vector3(screenDelta.x, screenDelta.y, 0f) * unitsPerPixel;
            ClampToBounds();
        }

        // 핀치 배율과 중심점으로 확대·축소한다 (중심점 아래의 맵 위치를 유지)
        private void HandlePinched(float scaleFactor, Vector2 screenCenter)
        {
            if (scaleFactor <= 0f || _fitSize <= 0f) return;

            Vector3 before = ScreenToWorld(screenCenter);
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize / scaleFactor,
                _fitSize * _minZoomRatio, _fitSize * _maxZoomRatio);
            Vector3 after = ScreenToWorld(screenCenter);
            _camera.transform.position += before - after;
            ClampToBounds();
        }

        // 카메라 중심이 맵 밖으로 벗어나지 않게 제한한다
        private void ClampToBounds()
        {
            Vector3 position = _camera.transform.position;
            position.x = Mathf.Clamp(position.x, _mapBounds.min.x, _mapBounds.max.x);
            position.y = Mathf.Clamp(position.y, _mapBounds.min.y, _mapBounds.max.y);
            _camera.transform.position = position;
        }
    }
}