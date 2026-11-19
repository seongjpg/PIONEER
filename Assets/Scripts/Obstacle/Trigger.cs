// 역할: 지정한 면의 진입을 누적하여 해제되는 1·2·3·4방향 공용 블록
// 의존: GridObject, IDirectionalInteractor, BoxCollider2D, SpriteRenderer
// 잠금 중에는 공이 관통하고 내부 오브젝트는 비활성
// 해제 후에는 블록의 충돌을 끄고 내부 오브젝트를 켜서 이동체와 상호작용
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.Objects
{
    // 해제 시 자신의 충돌을 끄고 내부 오브젝트를 활성화
    [RequireComponent(typeof(BoxCollider2D))]
    public class Trigger : GridObject
    {
        // 각 면을 서로 다른 비트로 표현. Left | Right처럼 여러 면을 지정 가능
        [Flags]
        public enum Sides
        {
            None = 0, Left = 1, Right = 2, Up = 4, Down = 8,
            All = Left | Right | Up | Down
        }

        [Tooltip("월드 기준으로 해제에 필요한 면을 선택합니다. None은 해제되지 않는 잘못된 설정입니다.")]
        [SerializeField] private Sides _requiredSides = Sides.All;
        [SerializeField] private Transform _visual;
        [SerializeField] private Sprite _blockSprite;
        [SerializeField] private Sprite _openSprite;
        [SerializeField] private Sprite _leftSprite;
        [SerializeField] private Sprite _rightSprite;
        [SerializeField] private Sprite _upSprite;
        [SerializeField] private Sprite _downSprite;
        [Tooltip("내부에 생성할 GridObject 프리팹 또는 기존 자식 GridObject. 비워 두면 빈 블록으로 동작.")]
        [SerializeField] private GridObject _content;
        // 프리팹에서 생성하거나 기존 자식에서 가져온 실제 내부 오브젝트
        private GridObject _contentInstance;

        // 프리팹의 요구 조건(_requiredSides)과 실제 진입으로 켜진 상태를 분리
        private Sides _activeSides;
        // 실행 취소 또는 재시작 시 복원할 활성 상태
        private Sides _savedSides;
        private SpriteRenderer _body;
        // 배열 순서는 Sides의 비트 순서인 Left, Right, Up, Down과 일치
        private readonly SpriteRenderer[] _indicators = new SpriteRenderer[4];
        private BoxCollider2D _collider;
        // 자식 초기화 전에 내부 GameObject가 꺼지지 않도록 Start 완료 여부 구분
        private bool _started;
        // 콜라이더별 소유 이동체와 이동체별 접촉 개수 관리. 다중 콜라이더의 중복 진입 방지
        private readonly Dictionary<Collider2D, IDirectionalInteractor> _contacts =
            new Dictionary<Collider2D, IDirectionalInteractor>();
        private readonly Dictionary<IDirectionalInteractor, int> _contactCounts =
            new Dictionary<IDirectionalInteractor, int>();

        // 실제 방문한 필수 면만 반환. 처음부터 켜져 보이는 비필수 면은 제외
        public Sides ActiveSides => _activeSides;
        // 정의된 네 방향 외의 비트 제거
        public Sides RequiredSides => _requiredSides & Sides.All;
        // 필수 면이 전부 켜지면 해제. None 설정은 해제 불가
        public bool IsOpen => RequiredSides != Sides.None &&
            (_activeSides & RequiredSides) == RequiredSides;

        // 참조와 설정 확인 후 방향 표시를 한 번 생성
        private void Awake()
        {
            _collider = GetComponent<BoxCollider2D>();
            _collider.isTrigger = true;
            if (RequiredSides == Sides.None)
                Debug.LogError("[Trigger] Required Sides에 최소 한 방향을 지정하세요.", this);

            if (_visual != null) _body = _visual.GetComponent<SpriteRenderer>();
            if (_body != null)
            {
                if (_blockSprite == null) _blockSprite = _body.sprite;
                _indicators[0] = CreateIndicator("Left", _leftSprite);
                _indicators[1] = CreateIndicator("Right", _rightSprite);
                _indicators[2] = CreateIndicator("Up", _upSprite);
                _indicators[3] = CreateIndicator("Down", _downSprite);
            }
            RefreshVisual();
        }

        // 내부 오브젝트를 맵에 등록한 뒤 잠금 상태 적용
        private void Start()
        {
            if (_content != null)
            {
                if (_content != this && _content.transform.IsChildOf(transform))
                    _contentInstance = _content;
                else if (!_content.gameObject.scene.IsValid())
                {
                    // 프리팹 에셋은 블록마다 한 번 생성하고 같은 칸 중앙에 배치
                    _contentInstance = Instantiate(_content, transform, false);
                    _contentInstance.transform.localPosition = Vector3.zero;
                }
                else
                    Debug.LogError("[Trigger] Content에는 GridObject 프리팹 또는 이 블록의 자식을 지정하세요.", this);
            }

            // 자식도 맵 신호와 실행 상태 저장·복원을 받도록 등록
            // ObjectTile.StartUp에서 부모 Initialize 완료 후 실행
            if (_contentInstance != null && Map != null)
                _contentInstance.Initialize(Map, Cell, IsPlacedByPlayer);
            // 자식의 Awake 초기화 완료 후 잠금 상태에 맞춰 비활성화
            if (_contentInstance != null && !_contentInstance.gameObject.activeSelf)
                _contentInstance.gameObject.SetActive(true);
            _started = true;
            RefreshVisual();
        }

        // 이동체 종류와 무관하게 블록에서 접촉과 활성화 처리
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isActiveAndEnabled || IsOpen || other.transform.IsChildOf(transform) || _contacts.ContainsKey(other)) return;
            // 방향 인터페이스를 구현한 이동체만 접촉 대상으로 처리
            // 자식 콜라이더에서도 부모의 이동 스크립트 검색 가능
            IDirectionalInteractor interactor = other.GetComponentInParent<IDirectionalInteractor>();
            if (interactor == null) return;
            Vector2Int direction = interactor.InteractionDirection;
            if (direction == Vector2Int.zero) return;

            _contacts.Add(other, interactor);
            _contactCounts.TryGetValue(interactor, out int count);
            _contactCounts[interactor] = count + 1;
            if (count > 0) return; // 여러 콜라이더를 가진 이동체도 한 진입당 한 번만 처리

            RegisterEntry(direction);
        }

        // 모든 콜라이더가 빠져나가면 다음 진입 허용. 출구 방향은 활성화 대상에서 제외
        private void OnTriggerExit2D(Collider2D other)
        {
            if (!_contacts.TryGetValue(other, out IDirectionalInteractor interactor)) return;
            _contacts.Remove(other);
            int count = _contactCounts[interactor] - 1;
            if (count == 0) _contactCounts.Remove(interactor);
            else _contactCounts[interactor] = count;
        }

        // 비활성화 시 Exit 콜백과 별도로 접촉 기록 정리
        private void OnDisable() { ClearContacts(); }

        private void ClearContacts()
        {
            _contacts.Clear();
            _contactCounts.Clear();
        }

        // 물리 진입 또는 외부 게임 로직에서 호출. 진입면만 활성화
        public void RegisterEntry(Vector2Int movementDirection)
        {
            if (IsOpen) return;
            // 이동 방향의 반대 면을 진입면으로 판정. 오른쪽으로 이동하면 왼쪽 면 활성화
            Sides entry = Sides.None;
            if (movementDirection == Vector2Int.right) entry = Sides.Left;
            else if (movementDirection == Vector2Int.left) entry = Sides.Right;
            else if (movementDirection == Vector2Int.down) entry = Sides.Up;
            else if (movementDirection == Vector2Int.up) entry = Sides.Down;

            // 요구하지 않은 면은 통과만 허용하고 활성 상태 기록에서 제외
            // &로 필수 면만 선택하고 |로 기존 활성 상태에 새 면 추가
            Sides next = _activeSides | (entry & RequiredSides);
            if (next == _activeSides) return;
            _activeSides = next;
            RefreshVisual();
        }

        // MapRoot에서 실행 전에 호출. 내부 오브젝트는 별도 등록을 통해 자신의 상태 저장
        public override void SaveRunState() { _savedSides = _activeSides; }

        // 실행 종료 시 방향, 외형, 충돌, 내부 활성 여부를 저장한 상태로 복원
        public override void RestoreRunState()
        {
            ClearContacts();
            _activeSides = _savedSides;
            RefreshVisual();
        }

        // 본체보다 한 단계 위에 그릴 방향 표시 생성. 생성한 표시는 접촉마다 재사용
        private SpriteRenderer CreateIndicator(string side, Sprite sprite)
        {
            var indicator = new GameObject("Activated" + side).AddComponent<SpriteRenderer>();
            indicator.transform.SetParent(_visual, false);
            indicator.sprite = sprite;
            indicator.sharedMaterial = _body.sharedMaterial;
            indicator.sortingLayerID = _body.sortingLayerID;
            indicator.sortingOrder = _body.sortingOrder + 1;
            return indicator;
        }

        // 잠금·해제 상태에 따라 외형과 물리 접촉 대상을 함께 전환
        private void RefreshVisual()
        {
            if (_body != null)
            {
                _body.sprite = IsOpen ? _openSprite : _blockSprite;
                // 해제 시 본체를 숨기므로 openSprite도 화면에서 숨김
                _body.enabled = !IsOpen;
            }
            if (_collider != null) _collider.enabled = !IsOpen;
            // 잠금 중에는 내부 콜라이더도 비활성화. 해제 후 내부 오브젝트에서 직접 접촉 처리
            // 새 접촉은 다음 물리 처리에서 판정. 내부 효과는 해당 오브젝트의 접촉 로직에서 실행
            if (_started && _contentInstance != null) _contentInstance.gameObject.SetActive(IsOpen);
            for (int i = 0; i < _indicators.Length; i++)
            {
                if (_indicators[i] == null) continue;
                Sides side = (Sides)(1 << i);
                bool required = (RequiredSides & side) != 0;
                // 요구하지 않는 면은 처음부터 활성 이미지로 표시
                // 비필수 면은 표시만 활성화하고 실제 진입 기록과 해제 조건에서 제외
                _indicators[i].enabled = !IsOpen && (!required || (_activeSides & side) != 0);
            }
        }
    }
}
