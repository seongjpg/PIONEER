// 역할: 타일 팔레트로 추종체의 시작 칸을 지정하고, 실행 중 ReverseBall 프리팹을 생성한다.
// 의존: TileBase, ReverseBallController, MapRoot, MapLoader
// 에디터에서는 공 스프라이트만 보이고 실행 중에는 생성된 추종체가 그린다.

using Pioneer.ReverseBall;
using Pioneer.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 데칼코마니 공 시작 위치 타일
    [CreateAssetMenu(menuName = "Pioneer/Reverse Ball Tile")]
    public class ReverseBallTile : TileBase
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private Color _color = Color.cyan;
        [SerializeField] private ReverseBallController _objectPrefab;

        // 타일맵에 표시할 공과 실행 중 생성할 프리팹을 지정한다
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            tileData.sprite = Application.isPlaying ? null : _sprite;
            tileData.color = _color;
            tileData.transform = Matrix4x4.identity;
            tileData.colliderType = Tile.ColliderType.None;
            tileData.gameObject = _objectPrefab != null ? _objectPrefab.gameObject : null;
            tileData.flags = TileFlags.LockAll | TileFlags.InstantiateGameObjectRuntimeOnly;
        }

        // 칠한 칸을 스폰으로 정하고, 이미 연결된 맵이면 원본도 바로 연결한다
        public override bool StartUp(Vector3Int position, ITilemap tilemap, GameObject go)
        {
            if (!Application.isPlaying || go == null) return true;

            MapRoot map = go.GetComponentInParent<MapRoot>();
            ReverseBallController follower = go.GetComponent<ReverseBallController>();
            if (map == null || follower == null)
            {
                Debug.LogError($"[ReverseBallTile] {name}: MapRoot 또는 ReverseBallController를 찾지 못했습니다. ({position})");
                return false;
            }

            follower.SetSpawn(map.MapGrid, position);
            // 맵 연결 전 생성된 추종체는 MapLoader가 맵을 연결할 때 함께 처리한다.
            MapLoader loader = Object.FindFirstObjectByType<MapLoader>();
            if (loader != null) loader.BindReverseBall(follower, map);
            return true;
        }
    }
}
