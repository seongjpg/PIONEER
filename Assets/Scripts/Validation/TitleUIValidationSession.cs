// 역할: Title 씬에서 시작해 기획서(PPT)의 UI use case를 실제 버튼 조작으로 검사한다.
//       타이틀(맵 선택 화면 이동·설정 창 열기·게임 종료), 설정 창(볼륨 3종·닫기), 맵 선택(월드 선택·맵 선택·월드로·타이틀로),
//       인게임 진입 후 진행도 저장·일시정지 설정 창·게임에서 나가기를 맡는다.
// 의존: GameManager·TitleUIController·각 Title View·VolumeSettingsView·AudioController·MapContainer·MapEntry(UI),
//       InGameManager·InGameUIController·PauseView·RunPanelView·HudView·ClearView(UI), LocalSaveRepository·ProgressData(Data), ValidationUtil
// 비고: 에디터 전용. 인게임에 들어갈 때는 검증 창에서 지정한 맵 씬만 고른다(지정 씬이 MapContainer에 없거나 잠겨 있으면 그 단계는 건너뜀).
//       저장 데이터(progress.json·볼륨 PlayerPrefs)를 바꾸므로 에디터가 시작 전에 백업하고 끝난 뒤 되돌린다.
//       '게임 종료'는 플레이 모드를 끝내므로 마지막에 누르고, 종료 직전 설정이 저장됐는지는 에디터가 플레이 모드 종료 후 확인한다.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Pioneer.Data;
using Pioneer.Objects;
using Pioneer.UI;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pioneer.Validation
{
    // Title·UI use case 검사 세션
    public class TitleUIValidationSession : ValidationSessionBase
    {
        private const float ScreenChangeLimit = 2f;
        private const float WaitLimit = 10f;

        private GameManager _gameManager;
        private TitleUIController _title;
        private TitleView _titleView;
        private SettingsView _settingsView;
        private WorldSelectView _worldSelectView;
        private MapSelectView _mapSelectView;
        private Vector2 _titleVolumeScreenCenter;
        private bool _hasTitleVolumeCenter;

        protected override IEnumerator Body()
        {
            Result.Verdict = "UI use case";
            ReportProgress("Title UI: 타이틀 대기");
            bool ready = false;
            yield return ValidationUtil.WaitUntil(BindTitle, WaitLimit, ok => ready = ok);
            if (!ready)
            {
                Result.Error = "Title 씬에서 GameManager·TitleUIController·각 View를 찾지 못했습니다.";
                yield break;
            }
            yield return null;

            yield return CheckSettings();
            MapTarget target = ChooseTarget();
            yield return CheckWorldAndMapSelect(target);
            if (target != null) yield return CheckInGame(target);
            else Result.AddUseCase("맵 선택 화면", "맵 선택", "선택 시 InGame 씬 로드", CheckStatus.Skip,
                "지정한 맵 씬 중 MapContainer에 등록되고 해금된 맵이 없어 인게임 진입을 건너뜁니다.");

            Result.AddUseCase("맵 선택 화면", "월드로 돌아가기", "NFR: Android 뒤로 가기 버튼도 같은 동작", CheckStatus.Manual,
                "에디터에서 뒤로 가기 키를 흉내 낼 수 없습니다. 기기에서 확인하세요 (TitleUIController.Update가 Escape 키로 처리).");

            yield return CheckQuit();
        }

        // ── 준비 ─────────────────────────────────────────────────────────

        private bool BindTitle()
        {
            _gameManager = GameManager.Instance;
            _title = FindFirstObjectByType<TitleUIController>();
            if (_gameManager == null || _title == null) return false;
            _titleView = ValidationUtil.GetField<TitleView>(_title, "_titleView");
            _settingsView = ValidationUtil.GetField<SettingsView>(_title, "_settingsView");
            _worldSelectView = ValidationUtil.GetField<WorldSelectView>(_title, "_worldSelectView");
            _mapSelectView = ValidationUtil.GetField<MapSelectView>(_title, "_mapSelectView");
            return _titleView != null && _settingsView != null && _worldSelectView != null && _mapSelectView != null
                && ValidationUtil.GetField<TitleModel>(_title, "_model") != null;
        }

        private TitleModel Model => ValidationUtil.GetField<TitleModel>(_title, "_model");

        // ── 설정 창 ──────────────────────────────────────────────────────

        private IEnumerator CheckSettings()
        {
            const string group = "설정 창";
            SettingsData settings = _gameManager.Settings;

            // 설정 창 열기: 타이틀에는 버튼이 없고, 월드 선택 화면 오른쪽 위 톱니 버튼으로 연다 (열 때 페이드가 있어 보일 때까지 기다린다)
            yield return OpenWorldSelect();
            Button settingsButton = ValidationUtil.GetField<Button>(_worldSelectView, "_settingsButton");
            bool clicked = ValidationUtil.Click(settingsButton);
            bool opened = false;
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_settingsView), WaitLimit, ok => opened = ok);
            Add("월드 선택", "설정 창 열기", "톱니 버튼 한 번 탭으로 창 표시", clicked && opened);

            VolumeSettingsView volume = _settingsView.Volume;
            Slider master = ValidationUtil.GetField<Slider>(volume, "_masterSlider");
            Slider sfx = ValidationUtil.GetField<Slider>(volume, "_sfxSlider");
            Slider bgm = ValidationUtil.GetField<Slider>(volume, "_bgmSlider");
            bool slidersMatch = master != null && sfx != null && bgm != null
                && Mathf.Approximately(master.value, settings.MasterVolume)
                && Mathf.Approximately(sfx.value, settings.SfxVolume)
                && Mathf.Approximately(bgm.value, settings.BgmVolume);
            Add("타이틀", "설정 창 열기", "저장된 값으로 슬라이더 초기화", slidersMatch,
                $"저장값 {settings.MasterVolume:0.00}/{settings.SfxVolume:0.00}/{settings.BgmVolume:0.00}, 슬라이더 {master?.value:0.00}/{sfx?.value:0.00}/{bgm?.value:0.00}");

            Button behindButton = ValidationUtil.GetField<Button>(_worldSelectView, "_backButton");
            bool blocked = IsCoveredBy(behindButton, _settingsView.transform, out string hitName);
            Add("월드 선택", "설정 창 열기", "NFR: 창 뒤의 버튼은 눌리지 않음", blocked, $"뒤로 버튼 위치의 맨 위 UI: {hitName}");

            if (volume != null)
            {
                RectTransform rect = volume.transform as RectTransform;
                _titleVolumeScreenCenter = ScreenCenterOf(rect);
                _hasTitleVolumeCenter = rect != null;
            }

            // 볼륨 3종
            AudioController audio = AudioController.Current;
            AudioMixer mixer = audio != null ? ValidationUtil.GetField<AudioMixer>(audio, "_mixer") : null;
            AudioSource bgmSource = audio != null ? ValidationUtil.GetField<AudioSource>(audio, "_bgmSource") : null;
            AudioSource sfxSource = audio != null ? ValidationUtil.GetField<AudioSource>(audio, "_sfxSource") : null;

            float newMaster = Different(settings.MasterVolume, 0.3f);
            float newSfx = Different(settings.SfxVolume, 0.4f);
            float newBgm = Different(settings.BgmVolume, 0.6f);

            if (master != null)
            {
                master.value = newMaster;
                yield return null;
                Add(group, "마스터 볼륨 조절", "슬라이더 이동 시 설정값 반영", Mathf.Approximately(_gameManager.Settings.MasterVolume, newMaster));
                Add(group, "마스터 볼륨 조절", "Audio Mixer Master 그룹에 즉시 반영", MixerMatches(mixer, "MasterVolume", newMaster, out string masterDetail), masterDetail);
            }

            if (sfx != null)
            {
                sfx.value = newSfx;
                bool played = false;
                yield return ValidationUtil.WaitUntil(() => sfxSource != null && sfxSource.isPlaying, 0.5f, ok => played = ok);
                bool sfxMixerOk = MixerMatches(mixer, "SfxVolume", newSfx, out string sfxDetail);
                Add(group, "효과음 볼륨 조절", "슬라이더 변경 시 SFX 그룹에 반영",
                    Mathf.Approximately(_gameManager.Settings.SfxVolume, newSfx) && sfxMixerOk, sfxDetail);
                Add(group, "효과음 볼륨 조절", "변경 시 확인용 효과음 재생", played,
                    played ? "" : "슬라이더를 바꿔도 효과음이 재생되지 않았습니다 (현재 HandleSfxVolumeChanged는 값만 저장).");
            }

            if (bgm != null)
            {
                bool wasPlaying = bgmSource != null && bgmSource.isPlaying;
                AudioClip clip = bgmSource != null ? bgmSource.clip : null;
                float timeBefore = bgmSource != null ? bgmSource.time : 0f;
                bgm.value = newBgm;
                yield return new WaitForSecondsRealtime(0.2f);
                bool bgmMixerOk = MixerMatches(mixer, "BgmVolume", newBgm, out string bgmDetail);
                Add(group, "배경음 볼륨 조절", "슬라이더 변경 시 BGM 그룹에 반영",
                    Mathf.Approximately(_gameManager.Settings.BgmVolume, newBgm) && bgmMixerOk, bgmDetail);
                if (wasPlaying)
                {
                    bool continuous = bgmSource.isPlaying && bgmSource.clip == clip && (bgmSource.time > timeBefore || bgmSource.loop);
                    Add(group, "배경음 볼륨 조절", "NFR: 재생 중인 배경음이 끊기지 않고 크기만 변함", continuous);
                }
                else
                {
                    Add(group, "배경음 볼륨 조절", "NFR: 재생 중인 배경음이 끊기지 않고 크기만 변함", CheckStatus.Skip, "Title에서 재생 중인 배경음이 없습니다.");
                }
            }

            // 설정 창 닫기 + 저장
            Button close = ValidationUtil.GetField<Button>(_settingsView, "_closeButton");
            bool closed = ValidationUtil.Click(close);
            yield return null;
            Add(group, "설정 창 닫기", "닫기 탭 시 창을 닫고 연 화면(월드 선택)으로 복귀",
                closed && ValidationUtil.IsHidden(_settingsView) && ValidationUtil.IsVisible(_worldSelectView));

            var repository = new LocalSaveRepository(ProgressPath);
            SettingsData reloaded = repository.LoadSettings();
            bool saved = Mathf.Approximately(reloaded.MasterVolume, newMaster) && Mathf.Approximately(reloaded.SfxVolume, newSfx)
                && Mathf.Approximately(reloaded.BgmVolume, newBgm);
            Add(group, "마스터 볼륨 조절", "NFR: 값 저장 — 앱 재실행 후에도 마지막 값 유지", saved,
                $"다시 읽은 값 {reloaded.MasterVolume:0.00}/{reloaded.SfxVolume:0.00}/{reloaded.BgmVolume:0.00}");
        }

        // ── 맵 선택 ──────────────────────────────────────────────────────

        private sealed class MapTarget
        {
            public int World;
            public int Map;
            public MapEntry Entry;
            public CaseRecord Solution;
        }

        private IEnumerator CheckWorldAndMapSelect(MapTarget target)
        {
            const string group = "맵 선택 화면";

            // 맵 선택 화면 이동: 월드 선택에 있으면 타이틀로 돌아간 뒤, 타이틀 화면 탭(StartClicked)으로 시작한다
            if (ValidationUtil.IsVisible(_worldSelectView))
            {
                ValidationUtil.Click(ValidationUtil.GetField<Button>(_worldSelectView, "_backButton"));
                yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_titleView), WaitLimit, _ => { });
            }
            float start = Time.realtimeSinceStartup;
            bool clicked = StartFromTitle();
            bool shown = false;
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_worldSelectView), WaitLimit, ok => shown = ok);
            float elapsed = Time.realtimeSinceStartup - start;
            int initialWorld = Model.GetInitialWorld();
            Add("타이틀", "맵 선택 화면 이동", "시작하기 탭 시 월드 선택 화면 표시", clicked && shown);
            Add("타이틀", "맵 선택 화면 이동", "처음 보여 주는 월드 = 마지막으로 플레이한 월드(없으면 첫 월드)", _worldSelectView.CurrentWorld == initialWorld,
                $"표시 {_worldSelectView.CurrentWorld}, 기대 {initialWorld}");
            Add("타이틀", "맵 선택 화면 이동", "NFR: 화면 전환 2초 이내", shown && elapsed <= ScreenChangeLimit, $"{elapsed:0.00}초");

            // 월드 카드: 해금된 월드만 선택 가능 (모든 월드를 넘겨 보며 확인)
            int worldCount = Model.GetWorldCount();
            int mismatched = 0;
            var lockDetail = new List<string>();
            for (int i = 0; i < worldCount; i++)
            {
                int world = _worldSelectView.CurrentWorld;
                Button card = CurrentCardButton();
                bool canClick = ValidationUtil.CanClick(card);
                bool unlocked = _gameManager.IsWorldUnlocked(world);
                if (canClick != unlocked) mismatched++;
                lockDetail.Add($"W{world + 1}:{(unlocked ? "열림" : "잠김")}/{(canClick ? "누름가능" : "누름불가")}");
                if (worldCount <= 1) break;
                SlideNext();
                yield return new WaitForSecondsRealtime(0.4f);
            }
            Add(group, "월드 선택", "해금된 월드만 선택 가능", mismatched == 0, string.Join(", ", lockDetail));

            int targetWorld = target != null ? target.World : 0;
            yield return SlideTo(targetWorld);

            // 월드 선택 → 맵 목록
            Button targetCard = CurrentCardButton();
            if (!ValidationUtil.CanClick(targetCard))
            {
                Add(group, "월드 선택", "선택 시 그 월드의 맵 목록 표시", CheckStatus.Skip, $"월드 {targetWorld + 1}이(가) 잠겨 있습니다.");
                yield break;
            }
            ValidationUtil.Click(targetCard);
            bool mapListShown = false;
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_mapSelectView), WaitLimit, ok => mapListShown = ok);
            Add(group, "월드 선택", "선택 시 그 월드의 맵 목록 표시", mapListShown && Model.SelectedWorld == targetWorld,
                $"선택 월드 {Model.SelectedWorld + 1}");

            // 맵 타일: 해금된 맵만 선택 가능
            List<MapTileView> tiles = ValidationUtil.GetField<List<MapTileView>>(_mapSelectView, "_tiles");
            int mapCount = Model.GetMapCount(targetWorld);
            int tileMismatch = 0;
            for (int i = 0; tiles != null && i < mapCount && i < tiles.Count; i++)
            {
                bool canClick = ValidationUtil.CanClick(ValidationUtil.GetField<Button>(tiles[i], "_button"));
                if (canClick != _gameManager.IsMapUnlocked(targetWorld, i)) tileMismatch++;
            }
            Add(group, "맵 선택", "해금된 맵만 선택 가능", tiles != null && tileMismatch == 0, $"맵 {mapCount}개 중 불일치 {tileMismatch}개");

            // 월드로 돌아가기
            Button mapBack = ValidationUtil.GetField<Button>(_mapSelectView, "_backButton");
            ValidationUtil.Click(mapBack);
            bool worldShown = false;
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_worldSelectView) && ValidationUtil.IsHidden(_mapSelectView), WaitLimit, ok => worldShown = ok);
            Add(group, "월드로 돌아가기", "뒤로 탭 시 월드 목록 표시, 보던 월드 위치 유지", worldShown && _worldSelectView.CurrentWorld == targetWorld,
                $"표시 월드 {_worldSelectView.CurrentWorld + 1}, 보던 월드 {targetWorld + 1}");

            // 타이틀로 돌아가기
            Button worldBack = ValidationUtil.GetField<Button>(_worldSelectView, "_backButton");
            float backStart = Time.realtimeSinceStartup;
            ValidationUtil.Click(worldBack);
            bool titleShown = false;
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_titleView), WaitLimit, ok => titleShown = ok);
            float backElapsed = Time.realtimeSinceStartup - backStart;
            Add(group, "타이틀로 돌아가기", "월드 목록에서 뒤로 탭 시 타이틀 화면 표시", titleShown);
            Add(group, "타이틀로 돌아가기", "NFR: 화면 전환 2초 이내", titleShown && backElapsed <= ScreenChangeLimit, $"{backElapsed:0.00}초");
        }

        // 지정 씬 중 MapContainer에 등록되고 해금된 맵을 고른다 (정답을 아는 맵 우선)
        private MapTarget ChooseTarget()
        {
            MapContainer container = _gameManager.MapContainer;
            if (container == null) return null;
            MapTarget best = null;
            foreach (string sceneName in Job.AllowedMapScenes)
            {
                if (!container.TryFindByScene(sceneName, out int world, out int map)) continue;
                if (!_gameManager.IsMapUnlocked(world, map) || !container.TryGetEntry(world, map, out MapEntry entry)) continue;
                CaseRecord solution = Job.KnownSolutions.Find(s => s.SceneName == sceneName);
                var candidate = new MapTarget { World = world, Map = map, Entry = entry, Solution = solution };
                if (best == null || (best.Solution == null && solution != null)) best = candidate;
            }
            return best;
        }

        private Button CurrentCardButton()
        {
            WorldCardView card = ValidationUtil.GetField<WorldCardView>(_worldSelectView, "_currentCard");
            return card != null ? ValidationUtil.GetField<Button>(card, "_button") : null;
        }

        private IEnumerator SlideTo(int world)
        {
            int guard = Model.GetWorldCount() + 1;
            while (_worldSelectView.CurrentWorld != world && guard-- > 0)
            {
                SlideNext();
                yield return new WaitForSecondsRealtime(0.4f);
            }
        }

        // 타이틀 화면 탭과 같다 (타이틀에는 버튼이 없어 시작 이벤트를 직접 낸다)
        private bool StartFromTitle()
        {
            return ValidationUtil.IsVisible(_titleView) && ValidationUtil.RaiseEvent(_titleView, "StartClicked");
        }

        // 월드 선택 화면이 아니면 타이틀에서 시작해 월드 선택이 보일 때까지 기다린다 (원형 전환 시간 포함)
        private IEnumerator OpenWorldSelect()
        {
            if (ValidationUtil.IsVisible(_worldSelectView)) yield break;
            StartFromTitle();
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_worldSelectView), WaitLimit, _ => { });
        }

        // 다음 월드로 넘긴다: 화살표 버튼이 있으면 누르고, 없으면(화면 좌우 탭·스와이프 방식) 넘기기를 직접 부른다
        private void SlideNext()
        {
            if (ValidationUtil.Click(ValidationUtil.GetField<Button>(_worldSelectView, "_nextButton"))) return;
            MethodInfo slide = typeof(WorldSelectView).GetMethod("Slide", BindingFlags.Instance | BindingFlags.NonPublic);
            slide?.Invoke(_worldSelectView, new object[] { 1 });
        }

        // ── 인게임 (GameManager가 있는 실제 흐름) ─────────────────────────

        private IEnumerator CheckInGame(MapTarget target)
        {
            if (!Job.AllowedMapScenes.Contains(target.Entry.MapSceneName)) yield break;

            // 타이틀 → 시작하기 → 월드 → 맵 타일
            yield return OpenWorldSelect();
            yield return SlideTo(target.World);
            ValidationUtil.Click(CurrentCardButton());
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_mapSelectView), WaitLimit, _ => { });

            List<MapTileView> tiles = ValidationUtil.GetField<List<MapTileView>>(_mapSelectView, "_tiles");
            Button tileButton = tiles != null && target.Map < tiles.Count ? ValidationUtil.GetField<Button>(tiles[target.Map], "_button") : null;
            float loadStart = Time.realtimeSinceStartup;
            bool clicked = ValidationUtil.Click(tileButton);
            InGameManager manager = null;
            bool loaded = false;
            yield return ValidationUtil.WaitUntil(() =>
            {
                if (manager == null) manager = FindFirstObjectByType<InGameManager>();
                return manager != null && manager.MapLoader != null && manager.MapLoader.CurrentMap != null && manager.CurrentState is EditState;
            }, WaitLimit * 2f, ok => loaded = ok);
            float loadTime = Time.realtimeSinceStartup - loadStart;
            Add("맵 선택 화면", "맵 선택", "선택 시 InGame 씬 로드", clicked && loaded,
                $"{target.Entry.MapSceneName} (월드 {target.World + 1}, 맵 {target.Map + 1})");
            Add("맵 선택 화면", "맵 선택", "NFR: 맵 로드 2초 이내", loaded && loadTime <= ScreenChangeLimit, $"{loadTime:0.00}초");
            if (!loaded) yield break;

            MapRoot map = manager.MapLoader.CurrentMap;
            InGameUIController ui = FindFirstObjectByType<InGameUIController>();
            RunPanelView runPanel = ui != null ? ValidationUtil.GetField<RunPanelView>(ui, "_runPanelView") : null;
            HudView hud = ui != null ? ValidationUtil.GetField<HudView>(ui, "_hudView") : null;
            PauseView pause = ui != null ? ValidationUtil.GetField<PauseView>(ui, "_pauseView") : null;

            // 진행도 저장: 정답으로 클리어 → progress.json에 맵 ID 기록, 다음 맵 해금
            if (target.Solution != null && runPanel != null)
            {
                foreach (PlacementRecord placement in target.Solution.Placements)
                {
                    PlaceableTile tile = FindTile(map, placement.TileName);
                    if (tile != null) map.TryPlace(tile, placement.Cell);
                }
                manager.SetStartDirection(DirectionNames.FromName(target.Solution.Direction));
                yield return null;
                bool cleared = false;
                Action onCleared = () => cleared = true;
                manager.Cleared += onCleared;
                ValidationUtil.Click(ValidationUtil.GetField<Button>(runPanel, "_runButton"));
                yield return ValidationUtil.WaitUntil(() => cleared, 90f, _ => { });
                manager.Cleared -= onCleared;
                yield return null;

                ProgressData progress = new LocalSaveRepository(ProgressPath).LoadProgress();
                bool recorded = cleared && progress.IsCleared(target.Entry.MapId);
                Add("시스템", "진행도 저장", "클리어 시 progress.json에 자동 저장", recorded,
                    $"맵 ID '{target.Entry.MapId}', 클리어 {cleared}");
                if (_gameManager.MapContainer.HasNextMap(target.World, target.Map))
                {
                    Add("시스템", "진행도 저장", "다음 맵 해금은 클리어 기록으로 판정", _gameManager.IsMapUnlocked(target.World, target.Map + 1));
                }
                if (manager.CurrentState is ClearState) manager.Stop();
                yield return null;
            }
            else
            {
                Add("시스템", "진행도 저장", "클리어 시 progress.json에 자동 저장", CheckStatus.Skip,
                    "이 맵의 정답을 모릅니다 (맵 검증에서 정답을 찾지 못함).");
            }

            // 일시정지 창의 설정(볼륨) — Title 설정 창과 같은 위치·같은 값
            if (hud != null && pause != null)
            {
                ValidationUtil.Click(ValidationUtil.GetField<Button>(hud, "_pauseButton"));
                // 일시정지 창은 열 때 짧게 페이드하므로 다 보일 때까지 기다린다
                yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(pause), 1f, _ => { });
                Add("일시정지", "일시정지", "일시정지 탭 시 UI 표시(GameManager 있는 실제 흐름)", ValidationUtil.IsVisible(pause) && manager.IsPaused);
                Slider master = ValidationUtil.GetField<Slider>(pause.Volume, "_masterSlider");
                Add("설정 창", "설정 창 열기", "일시정지 창에서도 저장된 볼륨 표시",
                    master != null && Mathf.Approximately(master.value, _gameManager.Settings.MasterVolume));
                if (_hasTitleVolumeCenter)
                {
                    Vector2 pauseCenter = ScreenCenterOf(pause.Volume.transform as RectTransform);
                    float distance = Vector2.Distance(pauseCenter, _titleVolumeScreenCenter);
                    Add("설정 창", "설정 창 닫기", "NFR: 두 화면(타이틀·일시정지)에서 같은 위치", distance <= 8f, $"볼륨 영역 중심 차이 {distance:0.0}px");
                }

                // 게임에서 나가기
                float exitStart = Time.realtimeSinceStartup;
                bool exitClicked = ValidationUtil.Click(ValidationUtil.GetField<Button>(pause, "_exitButton"));
                bool back = false;
                string inGameScene = manager.gameObject.scene.name;
                yield return ValidationUtil.WaitUntil(() =>
                    SceneManager.GetActiveScene().name != inGameScene && BindTitle() && ValidationUtil.IsVisible(_mapSelectView),
                    WaitLimit * 2f, ok => back = ok);
                float exitTime = Time.realtimeSinceStartup - exitStart;
                Add("일시정지", "게임에서 나가기", "나가기 탭 시 Title의 해당 월드 맵 선택 화면 표시",
                    exitClicked && back && Model != null && Model.SelectedWorld == target.World, back ? $"월드 {Model.SelectedWorld + 1}" : "Title로 돌아오지 못함");
                Add("일시정지", "게임에서 나가기", "NFR: 씬 전환 2초 이내", back && exitTime <= ScreenChangeLimit, $"{exitTime:0.00}초");
                Add("타이틀", "맵 선택 화면 이동", "인게임에서 나온 경우 보던 월드의 맵 선택을 먼저 표시", back && ValidationUtil.IsVisible(_mapSelectView));
            }
        }

        // ── 게임 종료 ────────────────────────────────────────────────────

        private IEnumerator CheckQuit()
        {
            // 타이틀 화면으로 돌아간다
            if (!BindTitle()) yield break;
            if (ValidationUtil.IsVisible(_mapSelectView)) ValidationUtil.Click(ValidationUtil.GetField<Button>(_mapSelectView, "_backButton"));
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_worldSelectView) || ValidationUtil.IsVisible(_titleView), WaitLimit, _ => { });
            if (ValidationUtil.IsVisible(_worldSelectView)) ValidationUtil.Click(ValidationUtil.GetField<Button>(_worldSelectView, "_backButton"));
            yield return ValidationUtil.WaitUntil(() => ValidationUtil.IsVisible(_titleView), WaitLimit, _ => { });

            // 종료 버튼이 없어졌다: 타이틀에서 뒤로가기 키를 누른 것과 같은 TitleUIController.HandleQuitClicked를 부른다
            MethodInfo quit = typeof(TitleUIController).GetMethod("HandleQuitClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            if (quit == null || !ValidationUtil.IsVisible(_titleView))
            {
                Add("타이틀", "게임 종료", "뒤로가기(타이틀) 시 설정·진행도 저장 후 종료", CheckStatus.Fail, "타이틀 화면으로 돌아오지 못했거나 종료 처리를 찾지 못했습니다.");
                yield break;
            }

            // 저장하지 않은 설정 변경을 남긴 채 종료한다 → 플레이 모드가 끝난 뒤 에디터가 저장됐는지 본다
            float pending = Different(_gameManager.Settings.MasterVolume, 0.7f);
            _gameManager.SetMasterVolume(pending);
            Result.ExpectQuitSave = true;
            Result.ExpectedMasterVolume = pending;
            Result.ExpectedSfxVolume = _gameManager.Settings.SfxVolume;
            Result.ExpectedBgmVolume = _gameManager.Settings.BgmVolume;
            WriteResult();

            ExitPlayModeWhenDone = false;
            quit.Invoke(_title, null);
            yield return null;
        }

        // ── 도구 ─────────────────────────────────────────────────────────

        private static string ProgressPath => Path.Combine(Application.persistentDataPath, "progress.json");

        private void Add(string group, string useCase, string check, bool passed, string detail = "")
        {
            Result.AddUseCase(group, useCase, check, passed, detail);
        }

        private void Add(string group, string useCase, string check, string status, string detail)
        {
            Result.AddUseCase(group, useCase, check, status, detail);
        }

        private static PlaceableTile FindTile(MapRoot map, string tileName)
        {
            for (int i = 0; i < map.Inventory.Slots.Count; i++)
            {
                PlaceableTile tile = map.Inventory.Slots[i].Tile;
                if (tile != null && tile.name == tileName) return tile;
            }
            return null;
        }

        // 지금 값과 다른 시험값을 고른다
        private static float Different(float current, float preferred)
        {
            return Mathf.Abs(current - preferred) > 0.05f ? preferred : Mathf.Repeat(preferred + 0.25f, 1f);
        }

        private static bool MixerMatches(AudioMixer mixer, string parameter, float volume, out string detail)
        {
            detail = string.Empty;
            if (mixer == null)
            {
                detail = "AudioController의 AudioMixer가 없습니다.";
                return false;
            }
            if (!mixer.GetFloat(parameter, out float value))
            {
                detail = $"믹서 파라미터 '{parameter}'가 노출돼 있지 않습니다.";
                return false;
            }
            float expected = 20f * Mathf.Log10(Mathf.Clamp(volume, 0.0001f, 1f));
            detail = $"{parameter} {value:0.00}dB (기대 {expected:0.00}dB)";
            return Mathf.Abs(value - expected) < 0.05f;
        }

        // 버튼 위치에서 맨 위에 맞는 UI가 cover 아래에 있는지 (창이 뒤 버튼을 가리는지)
        private static bool IsCoveredBy(Button button, Transform cover, out string hitName)
        {
            hitName = "없음";
            if (button == null || EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current) { position = ScreenCenterOf(button.transform as RectTransform) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            if (hits.Count == 0) return false;
            hitName = hits[0].gameObject.name;
            return hits[0].gameObject.transform.IsChildOf(cover);
        }

        private static Vector2 ScreenCenterOf(RectTransform rect)
        {
            if (rect == null) return Vector2.zero;
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            return RectTransformUtility.WorldToScreenPoint(camera, center);
        }
    }
}
#endif