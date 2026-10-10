// 역할: 맵 전체가 보이도록 카메라를 맞추고, 드래그로 이동·핀치로 확대·축소한다.
// 의존: InGameInputRouter(팬·핀치 구독), Camera
// 비고: MapLoader가 맵을 불러올 때 FocusOn으로 초기 위치를 정한다.
using System;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵 맞춤과 팬·줌
    public class CameraController : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private InGameInputRouter _inputRouter;
        [SerializeField] private float _fitPadding;
        [SerializeField] private float _minZoomRatio;
        [SerializeField] private float _maxZoomRatio;

        private Bounds _mapBounds;
        private float _fitSize;

        public Camera Camera => _camera;

        // 팬·핀치 이벤트 구독
        private void OnEnable() { }

        // 팬·핀치 이벤트 구독 해제
        private void OnDisable() { }

        // 맵 영역에 맞춰 위치와 크기를 정한다
        public void FocusOn(Bounds mapBounds) => throw new NotImplementedException();

        // 화면 좌표를 월드 좌표로 바꾼다
        public Vector3 ScreenToWorld(Vector2 screenPosition) => throw new NotImplementedException();

        // 드래그 이동량만큼 카메라를 옮긴다
        private void HandlePanned(Vector2 screenDelta) => throw new NotImplementedException();

        // 핀치 배율과 중심점으로 확대·축소한다
        private void HandlePinched(float scaleFactor, Vector2 screenCenter) => throw new NotImplementedException();

        // 카메라가 맵 밖으로 너무 벗어나지 않게 제한한다
        private void ClampToBounds() => throw new NotImplementedException();
    }
}
