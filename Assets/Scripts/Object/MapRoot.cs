// 역할: 맵 프리팹의 루트로서 GridObject를 등록하고, 배치 반영과 런 상태 저장·복원을 맡는다.
// 의존: MapGrid, PlacementInventory, GridObject, PlaceableTile, Grid·Tilemap
// MapLoader가 Instantiate하며, 배치 명령은 이 클래스를 통해서만 맵을 바꾼다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 맵 루트: 오브젝트 등록·배치 반영·런 상태 관리
    public class MapRoot : MonoBehaviour
    {
        [SerializeField] private Grid _grid;
        [SerializeField] private Tilemap _objectTilemap;
        [SerializeField] private PlacementInventory _inventory;

        private MapGrid _mapGrid;
        private readonly List<GridObject> _objects = new List<GridObject>();

        public MapGrid MapGrid => _mapGrid;
        public PlacementInventory Inventory => _inventory;

        // MapGrid 생성과 참조 캐싱
        private void Awake() { }

        // 오브젝트를 등록한다
        public void Register(GridObject gridObject) => throw new NotImplementedException();

        // 오브젝트 등록을 해제한다
        public void Unregister(GridObject gridObject) => throw new NotImplementedException();

        // 해당 칸에 배치 오브젝트를 놓는다
        public bool TryPlace(PlaceableTile tile, Vector3Int cell) => throw new NotImplementedException();

        // 해당 칸의 배치 오브젝트를 제거한다
        public bool TryRemove(Vector3Int cell, out PlaceableTile removedTile) => throw new NotImplementedException();

        // 배치 오브젝트를 다른 칸으로 옮긴다
        public bool TryMove(Vector3Int fromCell, Vector3Int toCell) => throw new NotImplementedException();

        // 해당 칸에 놓인 오브젝트가 플레이어 배치인지 반환한다
        public bool IsPlacedByPlayer(Vector3Int cell) => throw new NotImplementedException();

        // 플레이어가 배치한 오브젝트를 모두 제거한다
        public void RemoveAllPlaced() => throw new NotImplementedException();

        // 런 시작 전 모든 오브젝트 상태를 저장한다
        public void SaveRunState() => throw new NotImplementedException();

        // 런 종료 후 모든 오브젝트 상태를 복원한다
        public void RestoreRunState() => throw new NotImplementedException();

        // 신호를 맵의 다른 오브젝트들에 전달한다
        public void BroadcastSignal(GridObject sender) => throw new NotImplementedException();

        // 카메라 맞춤용 맵 영역을 반환한다
        public Bounds GetWorldBounds() => throw new NotImplementedException();
    }
}
