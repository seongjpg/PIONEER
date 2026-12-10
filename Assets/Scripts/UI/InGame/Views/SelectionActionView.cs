// 역할: 맵에서 고른 배치 오브젝트 주위에 조작 아이콘을 띄운다. 왼쪽 = 삭제, 오른쪽 = 회전, 위 = 이동(누르고 끌기).
// 의존: Canvas, SelectionMoveHandle (입력을 이벤트로 InGameUIController에 알린다)
// 비고: 위치(선택된 칸 왼쪽·오른쪽·위쪽 변 가운데의 화면 좌표)는 InGameUIController가 매 프레임 넘겨 준다.
//       위치와 화면 가장자리 보정은 이 오브젝트가 아니라 최상위 Canvas를 기준으로 계산하므로, 이 오브젝트의 크기·스케일과 상관없다.
//       Canvas가 Screen Space - Camera면 그 Canvas의 카메라로 좌표를 바꾼다.
//       버튼 Pivot: 삭제 (1, 0.5)면 칸 왼쪽, 회전 (0, 0.5)면 칸 오른쪽, 이동 (0.5, 0)이면 칸 위쪽에 붙는다.
//       버튼은 UI라서 누르면 InGameInputRouter가 맵 탭으로 보내지 않는다. 숨길 때는 버튼을 꺼 터치를 막지 않게 한다.
//       이동 버튼을 끄는 동안 아이콘들은 옮겨 갈 칸을 따라 보이고, 놓는 곳 판정을 막지 않도록 터치를 통과시킨다 (이 오브젝트의 CanvasGroup).
//       이동 버튼은 끄는 동안 꺼지면 끌기가 끊기므로, 그동안 숨겨야 하면 켜 둔 채 투명하게만 숨긴다. SelectionMoveHandle은 없으면 붙인다.
//       이동 버튼을 끌지 않고 탭하면 MoveClicked(탭 이동 모드)를 알리고, 모드 중에는 버튼 색을 _moveArmedColor로 바꾼다.
//       공 방향 화살표 4개도 이 View가 맡는다 (ShowDirectionArrows/HideDirectionArrows). 선택 아이콘과 따로 켜고 끈다. 비어 있어도 된다.
//       이 View는 버튼들의 부모에 붙인다. 버튼 자신에 붙이면 숨길 때 View도 꺼진다. 회전·이동 버튼은 비어 있어도 된다.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 선택 오브젝트 조작 아이콘 View
    public class SelectionActionView : MonoBehaviour
    {
        [SerializeField] private Button _deleteButton;
        [SerializeField] private Vector2 _deleteOffset = new Vector2(-12f, 0f);
        [SerializeField] private Button _rotateButton;
        [SerializeField] private Vector2 _rotateOffset = new Vector2(12f, 0f);
        [SerializeField] private Button _moveButton;
        [SerializeField] private Vector2 _moveOffset = new Vector2(0f, 12f);
        // 탭 이동 모드일 때 이동 버튼 색
        [SerializeField] private Color _moveArmedColor = new Color(0.910f, 0.439f, 0.251f, 1f);
        [Header("공 방향 화살표 (위치·회전·Pivot·색은 코드가 정한다. 버튼 4개에 같은 화살표 그림만 넣으면 된다)")]
        [SerializeField] private Button _arrowUp;
        [SerializeField] private Button _arrowDown;
        [SerializeField] private Button _arrowLeft;
        [SerializeField] private Button _arrowRight;
        // 화살표 그림이 원래 가리키는 방향 (도, 0 = 오른쪽, 90 = 위, 180 = 왼쪽, -90 = 아래)
        [SerializeField] private float _arrowSpriteAngle;
        // 화살표 크기 = 칸 화면 크기 × 비율 (Canvas 단위, 최소·최대로 자른다)
        [SerializeField] private float _arrowCellRatio = 0.55f;
        [SerializeField] private float _arrowMinSize = 10f;
        [SerializeField] private float _arrowMaxSize = 48f;
        // 공 칸 가운데에서 이웃 타일 가운데까지 중 화살표 가운데를 둘 비율 (1 = 이웃 타일 가운데, 작을수록 공에 붙는다)
        [SerializeField, Range(0.3f, 1.2f)] private float _arrowDistanceRatio = 0.7f;
        // 지금 방향 화살표 색과 나머지 화살표 색, 나머지 화살표 크기 비율
        [SerializeField] private Color _arrowCurrentColor = new Color(0.910f, 0.439f, 0.251f, 1f);
        [SerializeField] private Color _arrowIdleColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private float _arrowIdleScale = 0.8f;
        // 고르려는(커서가 닿은) 화살표 크기. 지금 방향 화살표는 1
        [SerializeField] private float _arrowHoverScale = 1.25f;
        // 크기가 목표로 다가가는 빠르기 (클수록 빠름)
        [SerializeField] private float _arrowScaleSpeed = 18f;
        private readonly float[] _arrowScales = { 1f, 1f, 1f, 1f };
        // 화살표 윤곽선 (밝은 바닥 위에서도 보이게). 윤곽선 그림(icon_chevron_arrow_outline)을 넣으면 그 그림을 화살표 위에 겹쳐 꼭짓점까지 깔끔하게 그린다.
        // 비워 두면 Unity Outline 효과를 쓴다 (꼭짓점에 틈이 생길 수 있다)
        [SerializeField] private Sprite _arrowOutlineSprite;
        [SerializeField] private Color _arrowOutlineColor = Color.black;
        [SerializeField] private Vector2 _arrowOutlineDistance = new Vector2(1.5f, 1.5f);
        [SerializeField] private float _edgePadding = 8f;

        private readonly Vector3[] _corners = new Vector3[4];
        private Canvas _rootCanvas;
        private RectTransform _canvasRect;
        private SelectionMoveHandle _moveHandle;
        // 이 오브젝트(버튼들의 부모)의 CanvasGroup: 끄는 동안 터치 통과, 숨김 중 투명 처리
        private CanvasGroup _group;
        private Color _moveNormalColor = Color.white;

        public event Action DeleteClicked;
        public event Action RotateClicked;
        // 이동 버튼을 끌지 않고 탭함 (탭 이동 모드 켜기·끄기)
        public event Action MoveClicked;
        // 공 방향 화살표 탭 (상하좌우 단위 벡터)
        public event Action<Vector2Int> DirectionClicked;
        // 이동 버튼 끌기 시작, 끄는 중, 놓음(화면 좌표, 취소 여부)
        public event Action<Vector2> MoveDragStarted;
        public event Action<Vector2> MoveDragged;
        public event Action<Vector2, bool> MoveDragEnded;

        // 버튼 리스너와 이동 손잡이 연결, 처음 상태(숨김)
        private void Awake()
        {
            _deleteButton.onClick.AddListener(() => DeleteClicked?.Invoke());
            if (_rotateButton != null) _rotateButton.onClick.AddListener(() => RotateClicked?.Invoke());

            if (_moveButton != null)
            {
                _moveHandle = _moveButton.GetComponent<SelectionMoveHandle>();
                if (_moveHandle == null) _moveHandle = _moveButton.gameObject.AddComponent<SelectionMoveHandle>();
                _group = GetComponent<CanvasGroup>();
                if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();

                _moveHandle.DragStarted += HandleMoveDragStarted;
                _moveHandle.Dragged += position => MoveDragged?.Invoke(position);
                _moveHandle.DragEnded += HandleMoveDragEnded;
                _moveHandle.Clicked += () => MoveClicked?.Invoke();
                if (_moveButton.image != null) _moveNormalColor = _moveButton.image.color;
            }

            AddArrow(_arrowUp, Vector2Int.up);
            AddArrow(_arrowDown, Vector2Int.down);
            AddArrow(_arrowLeft, Vector2Int.left);
            AddArrow(_arrowRight, Vector2Int.right);
            Hide();
            HideDirectionArrows();
        }

        // 화살표 버튼에 방향 알림을 연결한다 (비어 있으면 건너뜀)
        private void AddArrow(Button arrow, Vector2Int direction)
        {
            if (arrow == null) return;
            arrow.onClick.AddListener(() => DirectionClicked?.Invoke(direction));
            if (arrow.image == null) return;

            if (_arrowOutlineSprite != null)
            {
                AddOutlineImage(arrow);
                return;
            }

            Outline outline = arrow.image.GetComponent<Outline>();
            if (outline == null) outline = arrow.image.gameObject.AddComponent<Outline>();
            outline.effectColor = _arrowOutlineColor;
            outline.effectDistance = _arrowOutlineDistance;
            // 흐린 화살표는 윤곽선도 같이 흐려지게 한다
            outline.useGraphicAlpha = true;
        }

        // 화살표와 같은 크기의 자식 이미지로 윤곽선 그림을 겹친다 (터치는 받지 않고, 화살표와 함께 돌고 커진다)
        private void AddOutlineImage(Button arrow)
        {
            var child = new GameObject("ArrowOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)child.transform;
            rect.SetParent(arrow.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = child.GetComponent<Image>();
            image.sprite = _arrowOutlineSprite;
            image.preserveAspect = arrow.image.preserveAspect;
            image.color = _arrowOutlineColor;
            image.raycastTarget = false;
        }

        // 공 칸의 상하좌우 이웃 타일에 방향 화살표를 보인다 (순서: 위, 아래, 왼쪽, 오른쪽)
        // 화살표는 그 타일이 화면에 보이는 모양을 따른다: 가운데에 놓이고, 맵 격자 방향을 가리키며, 기울어진 카메라에서는 타일처럼 납작해진다
        // 상태 배율: 나머지 = 기본, 지금 방향 = 선택 완료, 고르려는 방향 = 선택 예정(가장 크게)
        // showAll이 거짓이면 지금 방향 화살표 하나만 보인다 (늘 보이는 출발 방향 표시)
        public void ShowDirectionArrows(PlacementController.ArrowAnchor[] anchors, Vector2Int current, Vector2Int? hover, bool showAll)
        {
            if (!CacheCanvas() || anchors == null || anchors.Length < 4) return;

            ShowArrow(0, _arrowUp, anchors[0], Vector2Int.up, current, hover, showAll);
            ShowArrow(1, _arrowDown, anchors[1], Vector2Int.down, current, hover, showAll);
            ShowArrow(2, _arrowLeft, anchors[2], Vector2Int.left, current, hover, showAll);
            ShowArrow(3, _arrowRight, anchors[3], Vector2Int.right, current, hover, showAll);
        }

        // 공 방향 화살표를 모두 숨긴다
        public void HideDirectionArrows()
        {
            SetVisible(_arrowUp, false);
            SetVisible(_arrowDown, false);
            SetVisible(_arrowLeft, false);
            SetVisible(_arrowRight, false);
        }

        // 화살표 하나를 이웃 타일 가운데에 두고, 화면에 보이는 격자 방향(바깥쪽)으로 돌리고, 타일의 화면 모양만큼 늘이고 줄인다
        // 상태 배율은 목표값으로 부드럽게 바뀐다. 버튼에 손으로 넣은 Pivot·회전은 무시하고 여기서 다시 정한다
        private void ShowArrow(int index, Button arrow, PlacementController.ArrowAnchor anchor, Vector2Int direction,
            Vector2Int current, Vector2Int? hover, bool showAll)
        {
            if (arrow == null) return;
            bool isCurrent = direction == current;
            bool isHover = showAll && hover.HasValue && hover.Value == direction;
            bool visible = showAll || isCurrent;
            float target = isHover ? _arrowHoverScale : isCurrent ? 1f : _arrowIdleScale;

            // 새로 켜지는 화살표는 목표 크기에서 시작한다 (늘 보이던 화살표만 크기가 움직인다)
            if (!arrow.gameObject.activeSelf) _arrowScales[index] = target;
            SetVisible(arrow, visible);
            if (!visible) return;

            float step = 1f - Mathf.Exp(-_arrowScaleSpeed * Time.unscaledDeltaTime);
            _arrowScales[index] = Mathf.Lerp(_arrowScales[index], target, step);
            RectTransform rect = (RectTransform)arrow.transform;
            float canvasScale = _rootCanvas.scaleFactor > 0f ? _rootCanvas.scaleFactor : 1f;
            // 화살표 그림이 가리키는 축 = 타일의 진행 방향 길이, 가로지르는 축 = 타일의 옆 방향 길이 (Canvas 단위)
            float along = anchor.AlongSize / canvasScale * _arrowCellRatio;
            float across = anchor.AcrossSize / canvasScale * _arrowCellRatio;
            // 큰 쪽이 최소·최대 크기 안에 들도록 둘을 같은 비율로 맞춘다 (납작한 비율은 유지)
            float longest = Mathf.Max(along, across);
            float clamp = longest > 0f ? Mathf.Clamp(longest, _arrowMinSize, _arrowMaxSize) / longest : 1f;
            float baseSize = Mathf.Max(rect.rect.width, rect.rect.height);
            float unit = baseSize > 0f ? _arrowScales[index] * clamp / baseSize : 1f;

            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.Euler(0f, 0f, anchor.Angle - _arrowSpriteAngle);
            // 그림이 오른쪽(0°)을 가리킬 때 x가 진행 방향이다. 위·아래를 가리키는 그림이면 축을 바꾼다
            bool spriteSideways = Mathf.Abs(Mathf.Cos(_arrowSpriteAngle * Mathf.Deg2Rad)) >= 0.5f;
            rect.localScale = spriteSideways
                ? new Vector3(along * unit, across * unit, 1f)
                : new Vector3(across * unit, along * unit, 1f);
            if (arrow.image != null) arrow.image.color = isCurrent || isHover ? _arrowCurrentColor : _arrowIdleColor;

            Place(rect, Vector2.LerpUnclamped(anchor.Origin, anchor.Position, _arrowDistanceRatio), Vector2.zero);
        }

        // 선택된 칸 왼쪽에 삭제, 위에 이동, 회전할 수 있으면 오른쪽에 회전 아이콘을 보인다 (탭 이동 모드면 이동 아이콘 강조)
        public void Show(Vector2 leftAnchorScreen, Vector2 rightAnchorScreen, Vector2 topAnchorScreen, bool canRotate, bool moveArmed)
        {
            if (!CacheCanvas()) return;

            if (_group != null) _group.alpha = 1f;
            SetVisible(_deleteButton, true);
            Place((RectTransform)_deleteButton.transform, leftAnchorScreen, _deleteOffset);

            if (_moveButton != null)
            {
                SetVisible(_moveButton, true);
                Place((RectTransform)_moveButton.transform, topAnchorScreen, _moveOffset);
                if (_moveButton.image != null) _moveButton.image.color = moveArmed ? _moveArmedColor : _moveNormalColor;
            }

            if (_rotateButton != null)
            {
                SetVisible(_rotateButton, canRotate);
                if (canRotate) Place((RectTransform)_rotateButton.transform, rightAnchorScreen, _rotateOffset);
            }
        }

        // 아이콘을 모두 숨긴다 (이동 버튼을 끄는 중이면 그 버튼은 켜 둔다)
        public void Hide()
        {
            SetVisible(_deleteButton, false);
            SetVisible(_rotateButton, false);
            if (_moveHandle == null || !_moveHandle.IsDragging) SetVisible(_moveButton, false);
            else if (_group != null) _group.alpha = 0f;
        }

        // 이동 버튼 끌기 시작: 아이콘들이 놓는 곳 판정을 막지 않게 터치를 통과시킨다
        private void HandleMoveDragStarted(Vector2 position)
        {
            _group.blocksRaycasts = false;
            MoveDragStarted?.Invoke(position);
        }

        // 이동 버튼 놓음: 터치를 되돌리고 알린다
        private void HandleMoveDragEnded(Vector2 position, bool canceled)
        {
            _group.blocksRaycasts = true;
            MoveDragEnded?.Invoke(position, canceled);
        }

        // 버튼을 켜거나 끈다 (바뀔 때만, 비어 있으면 건너뜀)
        private static void SetVisible(Button button, bool visible)
        {
            if (button != null && button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
        }

        // 최상위 Canvas와 그 RectTransform을 찾아 둔다
        private bool CacheCanvas()
        {
            if (_canvasRect != null) return true;

            Canvas canvas = GetComponentInParent<Canvas>(true);
            if (canvas == null) return false;

            _rootCanvas = canvas.rootCanvas;
            _canvasRect = _rootCanvas.transform as RectTransform;
            return _canvasRect != null;
        }

        // 화면 좌표 + 오프셋 위치에 아이콘을 두고, Canvas 밖으로 나간 만큼 안쪽으로 민다
        private void Place(RectTransform icon, Vector2 screenPosition, Vector2 offset)
        {
            Camera uiCamera = _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _rootCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPosition, uiCamera, out Vector2 local)) return;

            icon.position = _canvasRect.TransformPoint(local + offset);

            icon.GetWorldCorners(_corners);
            Vector2 min = _canvasRect.InverseTransformPoint(_corners[0]);
            Vector2 max = _canvasRect.InverseTransformPoint(_corners[2]);
            Rect area = _canvasRect.rect;
            Vector2 shift = Vector2.zero;

            if (min.x < area.xMin + _edgePadding) shift.x = area.xMin + _edgePadding - min.x;
            else if (max.x > area.xMax - _edgePadding) shift.x = area.xMax - _edgePadding - max.x;
            if (min.y < area.yMin + _edgePadding) shift.y = area.yMin + _edgePadding - min.y;
            else if (max.y > area.yMax - _edgePadding) shift.y = area.yMax - _edgePadding - max.y;

            if (shift != Vector2.zero) icon.position = _canvasRect.TransformPoint(local + offset + shift);
        }
    }
}
