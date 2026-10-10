// 역할: 맵에 미리 놓이는 오브젝트 칸으로, 런타임에 동작 프리팹(GridObject)을 생성한다.
// 의존: TileBase(상속), GridObject, MapRoot
// Tile Palette로 칠하며, 제거·위치 변경은 허용하지 않는다.

using System;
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

        public Sprite Sprite => _sprite;
        public GridObject ObjectPrefab => _objectPrefab;
        public virtual bool CanRemove => false;
        public virtual bool CanMove => false;

        // 타일맵에 표시할 스프라이트와 생성할 프리팹을 지정한다
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData) => throw new NotImplementedException();

        // 생성된 프리팹을 맵과 칸에 연결한다
        public override bool StartUp(Vector3Int position, ITilemap tilemap, GameObject go) => throw new NotImplementedException();
    }
}
