// 역할: 배치 모드 표시(명세 3.6, 변경됨). 바닥 칸에만 그리드 선을 그리고, 손가락·커서 주변을 원형으로 강조하며,
//       놓을 칸에 고른 오브젝트의 2D 이미지를 반투명하게 보여 주고, 맵에서 고른 배치 오브젝트의 칸에 테두리를 그린다.
// 의존: MapRoot·MapGrid·ObjectTile·BorderObject(Objects), 셰이더 Pioneer/PlacementGrid
// 비고: 표시만 한다. 언제 보일지, 어느 칸에 무엇을 놓을 수 있는지는 InGameUIController가 PlacementController에 물어 정한다.
//       바닥 칸 = 칸 범위 안에서 테두리(BorderObject 프리팹을 만드는 ObjectTile, 즉 Border 타일)가 아닌 칸. MapFloorBaker와 같은 규칙이다.
//       모든 그림은 바닥 평면(Grid의 z = 0)에서 카메라 쪽으로 조금 띄워 그리므로, 카메라를 기울여도 바닥에 붙어 보이고 이동·확대를 따라간다.
//       크기 비율은 명세 3.6의 칸 40 기준 값이다: 선 두께 1/40칸.
//       강조는 명세의 "놓을 칸 강조(둥근 사각형)" 대신 사용자 결정(2026-11-14)에 따라 손가락·커서 중심의 원형이다.
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Pioneer.UI
{
    // 배치 미리보기 View (월드 공간)
    public class PlacementPreviewView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int PointerId = Shader.PropertyToID("_Pointer");
        private static readonly int PointerOnId = Shader.PropertyToID("_PointerOn");
        private static readonly int InnerRadiusId = Shader.PropertyToID("_InnerRadius");
        private static readonly int OuterRadiusId = Shader.PropertyToID("_OuterRadius");
        private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
        private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");

        [SerializeField] private Shader _gridShader;

        [Header("그리드 선 (명세 3.6: 1px / 칸 40, grid-line 28%)")]
        [SerializeField] private Color _lineColor = new Color32(0x6f, 0x8d, 0xa3, 0x47);
        [SerializeField] private float _lineWidthRatio = 1f / 40f;

        [Header("원형 강조 (칸 단위 반지름)")]
        [SerializeField] private Color _accentColor = new Color32(0xe8, 0x70, 0x40, 0xff);
        [SerializeField, Range(0f, 1f)] private float _fillAlpha = 0.2f;
        [SerializeField] private float _innerRadiusCells = 0.6f;
        [SerializeField] private float _outerRadiusCells = 1.6f;

        [Header("미리보기 (명세 3.6: 65%)")]
        [SerializeField, Range(0f, 1f)] private float _ghostAlpha = 0.65f;
        [SerializeField, Tooltip("모델 사진 미리보기를 세울 카메라 (비우면 Main Camera)")] private Camera _camera;
        [SerializeField, Tooltip("모델 사진 미리보기를 카메라 쪽으로 당기는 거리 (바닥·벽에 가려지지 않게)")] private float _modelGhostLift = 3f;

        [Header("맵에서 고른 오브젝트 테두리 (칸 단위 두께)")]
        [SerializeField] private Color _selectionColor = new Color32(0xe8, 0x70, 0x40, 0xff);
        [SerializeField] private float _selectionWidthRatio = 0.08f;

        [Header("그리기 순서")]
        [SerializeField] private float _surfaceOffset = 0.01f;
        [SerializeField] private int _sortingOrder = 2;

        private MeshRenderer _lineRenderer;
        private MeshRenderer _fillRenderer;
        private SpriteRenderer _ghost;
        private MeshRenderer _selectionRenderer;
        private Material _lineMaterial;
        private Material _fillMaterial;
        private Material _selectionMaterial;
        private Mesh _lineMesh;
        private Mesh _fillMesh;
        private Mesh _selectionMesh;
        private Mesh _blockedMesh;
        private Material _blockedMaterial;
        private Vector3Int? _selectionCell;

        private MapGrid _mapGrid;
        private Vector3 _up = Vector3.back;
        private Vector3 _xAxis = Vector3.right;
        private Vector3 _yAxis = Vector3.up;
        private float _cellSize = 1f;
        private readonly HashSet<Vector3Int> _floorCells = new HashSet<Vector3Int>();

        // 그릴 오브젝트와 재질을 만든다
        private void Awake()
        {
            if (_gridShader == null)
            {
                Debug.LogError("[PlacementPreviewView] Grid Shader(Pioneer/PlacementGrid)를 연결해야 합니다.");
                enabled = false;
                return;
            }

            _lineMaterial = new Material(_gridShader) { name = "PlacementGrid Lines" };
            _lineMaterial.SetColor(BaseColorId, _lineColor);
            _lineMaterial.SetColor(AccentColorId, _accentColor);
            _lineMaterial.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
            _lineMaterial.SetFloat(StencilPassId, (float)StencilOp.Replace);

            // 채움은 평소 투명하고, 원 안에서만 accent 20%가 된다
            _fillMaterial = new Material(_gridShader) { name = "PlacementGrid Fill" };
            _fillMaterial.SetColor(BaseColorId, WithAlpha(_accentColor, 0f));
            _fillMaterial.SetColor(AccentColorId, WithAlpha(_accentColor, _fillAlpha));
            _fillMaterial.SetFloat(StencilCompId, (float)CompareFunction.Always);
            _fillMaterial.SetFloat(StencilPassId, (float)StencilOp.Keep);

            // 선택 테두리는 원형 강조와 상관없이 한 색이고 스텐실을 쓰지 않는다
            _selectionMaterial = new Material(_gridShader) { name = "PlacementGrid Selection" };
            _selectionMaterial.SetColor(BaseColorId, _selectionColor);
            _selectionMaterial.SetColor(AccentColorId, _selectionColor);
            _selectionMaterial.SetFloat(PointerOnId, 0f);
            _selectionMaterial.SetFloat(StencilCompId, (float)CompareFunction.Always);
            _selectionMaterial.SetFloat(StencilPassId, (float)StencilOp.Keep);

            _fillMesh = new Mesh { name = "Placement floor fill" };
            _lineMesh = new Mesh { name = "Placement grid lines" };
            _selectionMesh = new Mesh { name = "Placement selection frame" };
            _fillRenderer = CreateMeshChild("Floor fill", _fillMesh, _fillMaterial, _sortingOrder);
            _lineRenderer = CreateMeshChild("Grid lines", _lineMesh, _lineMaterial, _sortingOrder + 1);
            _selectionRenderer = CreateMeshChild("Selection frame", _selectionMesh, _selectionMaterial, _sortingOrder + 2);

            // 금지 칸은 실행 중에도 바닥에 X로 표시한다. 렌더러만 만들며 물리 오브젝트는 생성하지 않는다.
            _blockedMaterial = new Material(_selectionMaterial) { name = "Placement blocked cells" };
            Color blockedColor = new Color(1f, 0.65f, 0.2f, 0.55f);
            _blockedMaterial.SetColor(BaseColorId, blockedColor);
            _blockedMaterial.SetColor(AccentColorId, blockedColor);
            _blockedMesh = new Mesh { name = "Placement blocked marks" };
            CreateMeshChild("Placement blocked marks", _blockedMesh, _blockedMaterial, _sortingOrder + 1);

            GameObject ghost = new GameObject("Ghost");
            ghost.transform.SetParent(transform, false);
            _ghost = ghost.AddComponent<SpriteRenderer>();
            _ghost.color = new Color(1f, 1f, 1f, _ghostAlpha);
            _ghost.sortingOrder = _sortingOrder + 3;

            SetGridVisible(false);
            ClearPointer();
            ClearSelection();
        }

        // 런타임에 만든 재질과 메시를 지운다
        private void OnDestroy()
        {
            if (_lineMaterial != null) Destroy(_lineMaterial);
            if (_fillMaterial != null) Destroy(_fillMaterial);
            if (_selectionMaterial != null) Destroy(_selectionMaterial);
            if (_lineMesh != null) Destroy(_lineMesh);
            if (_fillMesh != null) Destroy(_fillMesh);
            if (_selectionMesh != null) Destroy(_selectionMesh);
            if (_blockedMesh != null) Destroy(_blockedMesh);
            if (_blockedMaterial != null) Destroy(_blockedMaterial);
        }

        // 맵의 바닥 칸으로 그리드 선과 채움 메시를 만든다
        public void Build(MapRoot map)
        {
            if (!enabled) return;
            _mapGrid = map != null ? map.MapGrid : null;
            _floorCells.Clear();
            _lineMesh.Clear();
            _fillMesh.Clear();
            _blockedMesh.Clear();
            ClearPointer();
            ClearSelection();
            if (_mapGrid == null) return;

            // 그리드 축과 바닥 위쪽(카메라 쪽) 방향 (MapFloorBaker.TryReadShape와 같은 계산)
            Vector3 origin = _mapGrid.CellToWorld(Vector3Int.zero);
            _xAxis = _mapGrid.CellToWorld(Vector3Int.right) - origin;
            _yAxis = _mapGrid.CellToWorld(Vector3Int.up) - origin;
            _up = Vector3.Cross(_yAxis, _xAxis).normalized;
            _cellSize = _xAxis.magnitude;

            BoundsInt bounds = _mapGrid.CellBounds;
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    Vector3Int cell = new Vector3Int(x, y, bounds.zMin);
                    if (_mapGrid.IsInPlacementArea(cell) && !IsBorder(_mapGrid.GetTile(cell)))
                        _floorCells.Add(cell);
                }
            }

            BuildFill();
            BuildLines();
            BuildBlockedMarks();

            float inner = _innerRadiusCells * _cellSize;
            float outer = Mathf.Max(_outerRadiusCells * _cellSize, inner + 0.0001f);
            foreach (Material material in new[] { _lineMaterial, _fillMaterial })
            {
                material.SetFloat(InnerRadiusId, inner);
                material.SetFloat(OuterRadiusId, outer);
            }
        }

        // 그리드(선과 채움)를 보이거나 숨긴다
        public void SetGridVisible(bool visible)
        {
            if (!enabled) return;
            _lineRenderer.enabled = visible;
            _fillRenderer.enabled = visible;
            if (!visible) ClearPointer();
        }

        // 손가락·커서의 월드 위치를 중심으로 원형 강조를 켠다
        public void SetPointer(Vector3 worldPosition)
        {
            if (!enabled) return;
            // 매 프레임 불리므로 배열을 만들지 않는다
            Vector4 pointer = ToSurface(worldPosition, 0f);
            _lineMaterial.SetVector(PointerId, pointer);
            _lineMaterial.SetFloat(PointerOnId, 1f);
            _fillMaterial.SetVector(PointerId, pointer);
            _fillMaterial.SetFloat(PointerOnId, 1f);
        }

        // 원형 강조와 미리보기를 끈다
        public void ClearPointer()
        {
            if (_lineMaterial == null) return;
            _lineMaterial.SetFloat(PointerOnId, 0f);
            _fillMaterial.SetFloat(PointerOnId, 0f);
            HideGhost();
        }

        // 칸에 오브젝트 이미지를 반투명하게 보여 준다. sprite가 null이거나 바닥 칸이 아니면 숨긴다
        public void SetGhost(Sprite sprite, Vector3Int cell)
        {
            if (!enabled) return;
            if (sprite == null || _mapGrid == null || !_floorCells.Contains(cell))
            {
                HideGhost();
                return;
            }

            _ghost.sprite = sprite;
            Transform ghost = _ghost.transform;
            ghost.position = ToSurface(_mapGrid.CellToWorldCenter(cell), 2f);
            ghost.rotation = Quaternion.LookRotation(-_up, _yAxis.normalized);
            Vector2 size = sprite.bounds.size;
            float fit = Mathf.Max(size.x, size.y);
            float scale = fit > 0f ? _cellSize / fit : 1f;
            ghost.localScale = new Vector3(scale, scale, 1f);
            _ghost.enabled = true;
        }

        // 게임 카메라 각도로 찍은 모델 사진(ModelIconCache)을 카메라를 보게 세워, 칸에 놓인 실제 모델과 같은 자리·크기로 보여 준다.
        // 사진의 Pivot이 오브젝트 원점, Pixels Per Unit이 월드 1칸 크기에 맞춰져 있어 크기를 따로 맞추지 않는다
        public void SetModelGhost(Sprite sprite, Vector3Int cell)
        {
            if (!enabled) return;
            Camera view = _camera != null ? _camera : Camera.main;
            if (sprite == null || view == null || _mapGrid == null || !_floorCells.Contains(cell))
            {
                HideGhost();
                return;
            }

            _ghost.sprite = sprite;
            Transform ghost = _ghost.transform;
            Quaternion rotation = view.transform.rotation;
            // 정사영이라 시선 방향으로 당겨도 화면 위치는 그대로다. 바닥과 모델에 가려지지 않게 카메라 쪽으로 당긴다
            ghost.SetPositionAndRotation(_mapGrid.CellToWorldCenter(cell) - rotation * Vector3.forward * _modelGhostLift, rotation);
            Vector3 parentScale = ghost.parent != null ? ghost.parent.lossyScale : Vector3.one;
            ghost.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
            _ghost.enabled = true;
        }

        private void HideGhost()
        {
            if (_ghost != null) _ghost.enabled = false;
        }

        // 맵에서 고른 오브젝트의 칸 안쪽에 테두리를 그린다. null이면 숨긴다 (칸이 바뀔 때만 메시를 다시 만든다)
        public void SetSelection(Vector3Int? cell)
        {
            if (!enabled || _selectionCell == cell) return;
            if (!cell.HasValue || _mapGrid == null)
            {
                ClearSelection();
                return;
            }

            _selectionCell = cell;
            float width = _selectionWidthRatio * _cellSize;
            Vector3 dx = _xAxis.normalized * width;
            Vector3 dy = _yAxis.normalized * width;
            Vector3 sw = ToSurface(_mapGrid.CellToWorld(cell.Value), 1.5f);
            Vector3 se = sw + _xAxis;
            Vector3 nw = sw + _yAxis;
            Vector3 ne = se + _yAxis;

            List<Vector3> vertices = new List<Vector3>(16);
            List<int> triangles = new List<int>(24);
            AddQuad(vertices, triangles, sw, se, se + dy, sw + dy);                // 아래
            AddQuad(vertices, triangles, nw - dy, ne - dy, ne, nw);                // 위
            AddQuad(vertices, triangles, sw + dy, sw + dy + dx, nw - dy + dx, nw - dy); // 왼쪽
            AddQuad(vertices, triangles, se + dy - dx, se + dy, ne - dy, ne - dy - dx); // 오른쪽
            ApplyMesh(_selectionMesh, vertices, triangles);
            _selectionRenderer.enabled = true;
        }

        private void ClearSelection()
        {
            _selectionCell = null;
            if (_selectionMesh != null) _selectionMesh.Clear();
            if (_selectionRenderer != null) _selectionRenderer.enabled = false;
        }

        // 바닥 칸마다 사각형 하나 (원형 강조의 채움)
        private void BuildFill()
        {
            List<Vector3> vertices = new List<Vector3>(_floorCells.Count * 4);
            List<int> triangles = new List<int>(_floorCells.Count * 6);
            foreach (Vector3Int cell in _floorCells)
            {
                Vector3 sw = ToSurface(_mapGrid.CellToWorld(cell), 0.5f);
                AddQuad(vertices, triangles, sw, sw + _xAxis, sw + _xAxis + _yAxis, sw + _yAxis);
            }
            ApplyMesh(_fillMesh, vertices, triangles);
        }

        private void BuildBlockedMarks()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector3Int cell in _floorCells)
            {
                if (!_mapGrid.IsPlacementBlocked(cell)) continue;
                Vector3 center = ToSurface(_mapGrid.CellToWorldCenter(cell), 1f);
                Vector3 diagonalA = (_xAxis + _yAxis) * 0.22f;
                Vector3 diagonalB = (_xAxis - _yAxis) * 0.22f;
                Vector3 widthA = diagonalB.normalized * (_cellSize * 0.025f);
                Vector3 widthB = diagonalA.normalized * (_cellSize * 0.025f);
                AddQuad(vertices, triangles, center - diagonalA - widthA, center + diagonalA - widthA,
                    center + diagonalA + widthA, center - diagonalA + widthA);
                AddQuad(vertices, triangles, center - diagonalB - widthB, center + diagonalB - widthB,
                    center + diagonalB + widthB, center - diagonalB + widthB);
            }
            ApplyMesh(_blockedMesh, vertices, triangles);
        }

        // 바닥 칸의 네 변을 겹치지 않게 모아 얇은 사각형으로 그린다
        private void BuildLines()
        {
            HashSet<Vector2Int> horizontal = new HashSet<Vector2Int>();
            HashSet<Vector2Int> vertical = new HashSet<Vector2Int>();
            foreach (Vector3Int cell in _floorCells)
            {
                horizontal.Add(new Vector2Int(cell.x, cell.y));
                horizontal.Add(new Vector2Int(cell.x, cell.y + 1));
                vertical.Add(new Vector2Int(cell.x, cell.y));
                vertical.Add(new Vector2Int(cell.x + 1, cell.y));
            }

            int z = _mapGrid.CellBounds.zMin;
            float halfWidth = _lineWidthRatio * _cellSize * 0.5f;
            List<Vector3> vertices = new List<Vector3>((horizontal.Count + vertical.Count) * 4);
            List<int> triangles = new List<int>((horizontal.Count + vertical.Count) * 6);
            foreach (Vector2Int edge in horizontal) AddLine(vertices, triangles, new Vector3Int(edge.x, edge.y, z), _xAxis, halfWidth);
            foreach (Vector2Int edge in vertical) AddLine(vertices, triangles, new Vector3Int(edge.x, edge.y, z), _yAxis, halfWidth);
            ApplyMesh(_lineMesh, vertices, triangles);
        }

        // 칸 모서리 start에서 axis 방향으로 한 칸 길이의 선. 끝을 반 두께씩 늘려 꼭짓점이 비지 않게 한다
        private void AddLine(List<Vector3> vertices, List<int> triangles, Vector3Int start, Vector3 axis, float halfWidth)
        {
            Vector3 direction = axis.normalized;
            Vector3 side = Vector3.Cross(_up, direction).normalized * halfWidth;
            Vector3 a = ToSurface(_mapGrid.CellToWorld(start), 1f) - direction * halfWidth;
            Vector3 b = a + axis + direction * (halfWidth * 2f);
            AddQuad(vertices, triangles, a - side, b - side, b + side, a + side);
        }

        private void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int start = vertices.Count;
            vertices.Add(transform.InverseTransformPoint(p0));
            vertices.Add(transform.InverseTransformPoint(p1));
            vertices.Add(transform.InverseTransformPoint(p2));
            vertices.Add(transform.InverseTransformPoint(p3));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private static void ApplyMesh(Mesh mesh, List<Vector3> vertices, List<int> triangles)
        {
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        // 바닥 평면에서 카메라 쪽으로 _surfaceOffset × layer만큼 띄운 위치 (채움 0.5, 선 1, 미리보기 2)
        private Vector3 ToSurface(Vector3 world, float layer)
        {
            return world + _up * (_surfaceOffset * layer);
        }

        private MeshRenderer CreateMeshChild(string name, Mesh mesh, Material material, int sortingOrder)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = child.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = sortingOrder;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return meshRenderer;
        }

        // 테두리 칸: BorderObject 프리팹을 만드는 타일 (main 병합 후 DeathObject → BorderObject)
        private static bool IsBorder(TileBase tile)
        {
            return tile is ObjectTile objectTile && objectTile.ObjectPrefab is BorderObject;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
