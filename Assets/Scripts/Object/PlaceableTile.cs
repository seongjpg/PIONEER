// 역할: 플레이어가 배치하는 오브젝트 칸으로, 제거와 위치 변경이 가능하다.
// 의존: ObjectTile(상속)
// ObjectTile의 동작을 바꾸지 않고 확장만 하므로 ObjectTile 자리에 그대로 쓸 수 있다
// .
using UnityEngine;

namespace Pioneer.Objects
{
    // 배치 오브젝트 타일
    [CreateAssetMenu(menuName = "Pioneer/Placeable Tile")]
    public class PlaceableTile : ObjectTile
    {
        [SerializeField] private Sprite _listIcon;

        public Sprite ListIcon => _listIcon;
        public override bool CanRemove => true;
        public override bool CanMove => true;
    }
}
