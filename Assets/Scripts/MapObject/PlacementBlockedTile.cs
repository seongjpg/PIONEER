// 역할: 플레이어 배치만 금지하는 바닥 표시. 공이나 다른 오브젝트에는 영향을 끼치지 않음
// GridObject·프리팹·콜라이더를 만들지 않아 이동 블록, 바람, 빔, 발사체의 상호작용 가능
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    [CreateAssetMenu(menuName = "Pioneer/Placement Blocked Tile")]
    public sealed class PlacementBlockedTile : TileBase
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField] private Color _color = new Color(1f, 0.65f, 0.2f, 0.65f);

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            // 플레이 중 표시는 PlacementPreviewView가 바닥 위에 그려짐
            tileData.sprite = Application.isPlaying ? null : _sprite;
            tileData.color = _color;
            tileData.transform = Matrix4x4.identity;
            tileData.colliderType = Tile.ColliderType.None;
            tileData.gameObject = null;
            tileData.flags = TileFlags.LockAll;
        }
    }
}
