// 역할: 맵 선택 화면 (명세 5장). 가운데 레벨 타일 그리드와 뒤로가기를 표시하고, 나타나고 사라질 때 페이드한다 (명세 4.5, 5.4, 6장).
// 의존: MapTileView, UITween, CanvasGroup (입력을 이벤트로 TitleUIController에 알린다)
// 비고: 타일 수는 그 월드의 맵 수다(5열 그리드, 위에서부터). 왼쪽 월드 카드는 뺐다 (사용자 결정 2026-11-14, 명세 5.2 삭제).
//       FadeIn: 기다린 뒤(0.05초) 0.3초 ease-out으로 나타난다. FadeOut: 0.25초 ease-out으로 사라진다. 도중에는 입력을 받지 않는다.
//       SetVisible은 진행 중인 페이드를 멈추고 바로 보이거나 숨긴다.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pioneer.UI
{
    // 맵 선택 View
    [RequireComponent(typeof(CanvasGroup))]
    public class MapSelectView : MonoBehaviour
    {
        [SerializeField] private Button _backButton;
        [SerializeField] private RectTransform _tileRoot;
        [SerializeField] private MapTileView _tilePrefab;

        [Header("테마 (명세 7장: 배경은 bg)")]
        [SerializeField] private WorldThemeSet _themeSet;
        [SerializeField] private Graphic _background;

        [Header("전환 (명세 6장)")]
        [SerializeField] private float _fadeInDelay = 0.05f;
        [SerializeField] private float _fadeInDuration = 0.3f;
        [SerializeField] private float _fadeOutDuration = 0.25f;

        private readonly List<MapTileView> _tiles = new List<MapTileView>();
        private CanvasGroup _canvasGroup;
        private Coroutine _fadeRoutine;
        private string _worldLabel = string.Empty;

        public event Action<int> MapSelected;
        public event Action BackClicked;

        // CanvasGroup 캐싱과 버튼 리스너 연결
        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _backButton.onClick.AddListener(() => BackClicked?.Invoke());
        }

        // 보여 줄 월드를 정한다 (타일 글자의 월드 번호, 테마가 있으면 배경을 그 월드의 bg 색으로)
        public void SetWorld(int worldNumber)
        {
            _worldLabel = worldNumber.ToString();
            if (_background != null && _themeSet != null && _themeSet.TryGet(worldNumber, out WorldTheme theme))
            {
                _background.color = theme.Background;
            }
        }

        // 맵 수만큼 타일을 준비한다 (모자라면 만들고, 남으면 숨긴다)
        public void BuildTiles(int mapCount)
        {
            if (_tilePrefab == null || _tileRoot == null)
            {
                Debug.LogError("[MapSelectView] Tile Prefab(MapTileView)과 Tile Root를 연결해야 합니다.");
                return;
            }

            while (_tiles.Count < mapCount)
            {
                MapTileView tile = Instantiate(_tilePrefab, _tileRoot);
                tile.Clicked += index => MapSelected?.Invoke(index);
                _tiles.Add(tile);
            }

            for (int i = 0; i < _tiles.Count; i++) _tiles[i].gameObject.SetActive(i < mapCount);
        }

        // 타일 하나를 "{월드}-{맵}" 글자와 상태로 채운다 (맵 번호는 1부터)
        public void SetTile(int mapIndex, bool cleared, bool unlocked)
        {
            if (mapIndex < 0 || mapIndex >= _tiles.Count) return;
            _tiles[mapIndex].SetTile(mapIndex, $"{_worldLabel}-{mapIndex + 1}", cleared, unlocked);
        }

        // 바로 보이거나 숨긴다 (닫으면 클릭도 받지 않는다)
        public void SetVisible(bool visible)
        {
            UITween.Stop(this, ref _fadeRoutine);
            ApplyAlpha(visible ? 1f : 0f, visible);
        }

        // 기다린 뒤 투명도 0 → 1로 나타난다. 다 나타난 뒤 입력을 받고 onComplete를 부른다
        public void FadeIn(Action onComplete = null)
        {
            UITween.Stop(this, ref _fadeRoutine);
            ApplyAlpha(0f, false);
            if (!isActiveAndEnabled)
            {
                ApplyAlpha(1f, true);
                onComplete?.Invoke();
                return;
            }

            _fadeRoutine = UITween.Play(this, _fadeInDelay, _fadeInDuration, UIEase.EaseOut,
                t => _canvasGroup.alpha = t,
                () =>
                {
                    _fadeRoutine = null;
                    ApplyAlpha(1f, true);
                    onComplete?.Invoke();
                });
        }

        // 현재 투명도에서 0으로 사라진다. 시작하자마자 입력을 막고, 끝나면 onComplete를 부른다
        public void FadeOut(Action onComplete = null)
        {
            UITween.Stop(this, ref _fadeRoutine);
            float from = _canvasGroup.alpha;
            ApplyAlpha(from, false);
            if (!isActiveAndEnabled || from <= 0f)
            {
                ApplyAlpha(0f, false);
                onComplete?.Invoke();
                return;
            }

            _fadeRoutine = UITween.Play(this, _fadeOutDuration * from, UIEase.EaseOut,
                t => _canvasGroup.alpha = Mathf.LerpUnclamped(from, 0f, t),
                () =>
                {
                    _fadeRoutine = null;
                    ApplyAlpha(0f, false);
                    onComplete?.Invoke();
                });
        }

        // 투명도와 입력 여부를 정한다
        private void ApplyAlpha(float alpha, bool interactive)
        {
            _canvasGroup.alpha = alpha;
            _canvasGroup.interactable = interactive;
            _canvasGroup.blocksRaycasts = interactive;
        }
    }
}
