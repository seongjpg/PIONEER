// 역할: 칸 좌표와 월드 좌표를 변환하고 배치 가능한 칸인지 판정한다.
// 의존: Grid, Tilemap
// MapRoot가 생성해 보유하는 순수 클래스.

using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pioneer.Objects
{
    // 맵 좌표 변환과 배치 가능 판정
    public class MapGrid
    {
        private readonly Grid _grid;
        private readonly Tilemap _objectTilemap;

        // 맵의 Grid와 오브젝트 Tilemap을 받아 만든다
        public MapGrid(Grid grid, Tilemap objectTilemap) => throw new NotImplementedException();

        // 칸 좌표를 칸 중앙의 월드 좌표로 바꾼다
        public Vector3 CellToWorldCenter(Vector3Int cell) => throw new NotImplementedException();

        // 월드 좌표를 칸 좌표로 바꾼다
        public Vector3Int WorldToCell(Vector3 worldPosition) => throw new NotImplementedException();

        // 칸이 맵 범위 안인지 반환한다
        public bool IsInside(Vector3Int cell) => throw new NotImplementedException();

        // 칸이 비어 있어 배치할 수 있는지 반환한다
        public bool CanPlace(Vector3Int cell) => throw new NotImplementedException();
    }
}
