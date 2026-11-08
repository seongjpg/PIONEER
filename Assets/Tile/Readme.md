# Templet 설명

현재 Ball·Object 계층이 구현되어있고, Object에서는 오브젝트의 작성 예시가 될 스크립트인 별 오브젝트(맵 오브젝트)와 벽 오브젝트(배치 오브젝트)가 있다.

## 구조

|범위|변경된 스크립트|
|-|-|
|Ball|BallController(이동·정렬·사망), BallModel(별·클리어, 순수 클래스), BallView(연출), BallMovement(방향 + 영구/일시)|
|Object|MapRoot(맵 루트·배치·런 저장/복원), MapGrid(좌표·범위), ObjectTile/PlaceableTile(타일 → 프리팹 생성), GridObject(오브젝트 기반), PlacementInventory/PlacementSlot(배치 수량)|
|Templet|시범용 StarObject, WallObject, MapTestDriver. 여기서 수정을 거치거나, 디벨롭을 거쳐 폐기해도 좋다|

## 제작 지향점

* 맵을 제작할 때 품이 덜 들어가는 구조가 되는 것을 목표로 작성함
* PlaceableTile 및 ObjectTile의 구현이 완료되었다면, 에디터에서 타일을 생성하여 타일 팔레트에 넣기만 하면 사용 가능 오브젝트풀에 업데이트가 되는 구조
* 맵 디자인과 오브젝트 구현의 병행 용이

## 오브젝트 지향점

* 새 오브젝트는 GridObject 상속 후 필요한 것만 재정의.
* 적용 순서는 BallController가 지정한 순서대로
* 콜라이더는 전부 BoxCollider2D 1×1, Is Trigger 켬.
* Time.deltaTime 사용 금지. 대기는 FixedUpdate 의 update 단위로 셈.
* 그냥 Update도 쓰면 안됨. 그냥 Update는 디바이스의 프레임레이트에 영향을 받습니다. 즉, 60hz모니터와 120hz 모니터에서의 실행 속도 차이가 2배 나게 됩니다....
* 미리 놓는 오브젝트는 ObjectTile, 플레이어 배치 오브젝트는 PlaceableTile로 만듦. 근데 PlaceableTile이 ObjectTile을 상속하므로, ObjectTile을 넣어야 할 자리에 PlaceableTile을 넣을 수도 있음(맵에 PlaceableTile로 되어있는 Wall 타일이 배치가 되어있습니다).

## 맵 지향점

* 맵 1개 = 프리팹 1개 (MapRoot + Grid + 자식 Tilemap).
* 오브젝트는 Tile Palette로 칠함. 실행 시 타일이 프리팹을 생성하고 타일 스프라이트는 숨김.
* 칸 크기 1. 좌표는 프로토타입 행 r -> 셀 y = -r.
* 맵 범위는 MapRoot의 Cell Bounds로 지정함(Size z = 1 필수). 범위 밖은 배치 불가.
* 배치·제거·이동은 MapRoot.TryPlace / TryRemove / TryMove로만 함.
* 공은 씬에 미리 둔 오브젝트 1개를 참조함. 프리펩 에셋에서 참조하지 않음.

## 테스트 가이드

테스트가이드대로 SampleScene에 제작해둔 테스트 환경이 있음

**준비**

1. 공(씬 오브젝트로 둘 것): 컴포넌트 - SpriteRenderer, Rigidbody2D, CircleCollider2D(Radius 0.45, Trigger 끔), BallController.
2. 프리팹: 별 3종(StarObject Tier 1/2/3), 벽(WallObject). 컴포넌트 - SpriteRenderer, BoxCollider2D 1×1 Trigger.
3. 타일 설정법 : Project > Create > Pioneer > Object Tile ×3(별), Placeable Tile ×1(벽).
4. 맵: MapRoot Cell Bounds Position (0,-7,0) / Size (10,8,1), Inventory Slots에 벽 1개.
5. 칠하기: 골드 , 실버 , 브론즈 .
6. MapTestDriver: Map, Ball, Wall Tile 연결, Spawn Cell.

**조작** : 1 : 브론즈 아래 벽 배치 / Enter : 런·정지 (현재 출발 방향은 아래로 고정.)

