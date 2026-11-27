// 역할: 맵에 미리 놓이는 오브젝트 칸으로, 런타임에 동작 프리팹(GridObject)을 생성한다.
// 의존: TileBase(상속), GridObject, MapRoot
// Tile Palette로 칠하며, 에디터에서는 스프라이트만 보이고 실행 중에는 프리팹이 그린다.

using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 미리 놓인 오브젝트 타일
    [CreateAssetMenu(menuName = "Pioneer/Object Tile")]
    public class ObjectTile : TileBase
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private GridObject _objectPrefab;
        [SerializeField, Tooltip("이 타일에 전용 모델이 없을 때 같은 맵 아트를 사용할 원본 타일입니다.")]
        private ObjectTile _visualSource;

        public Sprite Sprite => _sprite;
        public GridObject ObjectPrefab => _objectPrefab;
        internal ObjectTile VisualSource => _visualSource;

        // 타일맵에 표시할 스프라이트와 생성할 프리팹을 지정한다
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            // 실행 중에는 프리팹의 SpriteRenderer가 그리므로 타일 스프라이트를 비워 이중 표시를 막는다
            tileData.sprite = Application.isPlaying ? null : _sprite;
            tileData.color = Color.white;
            tileData.transform = Matrix4x4.identity;
            tileData.colliderType = Tile.ColliderType.None;
            tileData.gameObject = _objectPrefab != null ? _objectPrefab.gameObject : null;
            tileData.flags = TileFlags.LockTransform | TileFlags.InstantiateGameObjectRuntimeOnly;
        }

        // 생성된 프리팹을 맵과 칸에 연결한다
        public override bool StartUp(Vector3Int position, ITilemap tilemap, GameObject go)
        {
            if (!Application.isPlaying || go == null) return true;

            MapRoot map = go.GetComponentInParent<MapRoot>();
            GridObject gridObject = go.GetComponent<GridObject>();
            if (map == null || gridObject == null)
            {
                Debug.LogError($"[ObjectTile] {name}: MapRoot 또는 GridObject를 찾지 못했습니다. ({position})");
                return false;
            }

            gridObject.Initialize(map, position, map.IsPlacedByPlayer(position));
            // 옮겨서 다시 만들어진 오브젝트면 저장된 회전 상태를 되살린다
            map.ApplyStoredRotation(gridObject);
            return true;
        }
    }
}
