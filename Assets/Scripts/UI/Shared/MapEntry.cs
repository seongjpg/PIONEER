// 역할: 맵 1개의 고유 ID, 맵 씬 이름, 공 스폰 칸 좌표, 카메라 각도를 한 묶음으로 담는다.
// 의존: 없음 (에디터 한정 SceneAsset 참조)
// 비고: 에디터에서 씬 에셋을 연결하면 MapRegistry가 씬 이름을 채우며, ID는 진척도 저장 키라 한 번 정하면 바꾸지 않는다.
using System;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵 ID + 맵 씬 이름 + 스폰 좌표 + 카메라 각도
    [Serializable]
    public class MapEntry
    {
        [SerializeField] private string _mapId;
#if UNITY_EDITOR
        [SerializeField] private UnityEditor.SceneAsset _mapScene;
#endif
        [SerializeField] private string _mapSceneName;
        [SerializeField] private Vector3Int _spawnCell;
        [SerializeField] private AudioClip _bgmClip;
        [SerializeField] private bool _overrideCameraAngle;
        [SerializeField] private Vector3 _cameraAngle;

        public string MapId => _mapId;
        public string MapSceneName => _mapSceneName;
        public Vector3Int SpawnCell => _spawnCell;
        public AudioClip BgmClip => _bgmClip;
        public bool HasScene => !string.IsNullOrEmpty(_mapSceneName);

        // 각도 덮어쓰기가 켜진 맵이면 카메라 회전을 돌려준다 (꺼져 있으면 InGame 카메라 각도 유지)
        public bool TryGetCameraRotation(out Quaternion rotation)
        {
            rotation = Quaternion.Euler(_cameraAngle);
            return _overrideCameraAngle;
        }

#if UNITY_EDITOR
        // 연결한 씬 에셋의 이름으로 씬 이름을 맞춘다
        public void SyncSceneName()
        {
            if (_mapScene != null) _mapSceneName = _mapScene.name;
        }
#endif
    }
}