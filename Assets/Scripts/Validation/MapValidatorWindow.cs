// 역할: 맵 검증기 에디터 창. 검증할 씬 지정·설정, 시작·중지, 진행 상황, 결과(판정·정답·근접 실패·use case) 표시를 맡는다.
//       정답 등 배치 경우를 고르면 씬 뷰에 배치 오브젝트 위치를 표시하고, '재생'으로 실제 속도 런을 볼 수 있다.
// 의존: MapValidatorSettings, MapValidatorRunner, TestLogWriter, ValidationModels, MapRoot(씬 뷰 표시용 Grid 찾기)
// 비고: 메뉴 Pioneer > 맵 검증기. 지정한 씬만 검증하며 프로젝트의 다른 씬은 열지 않는다. 전체 경우 목록은 testLog.txt에 있다.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Pioneer.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pioneer.Validation.EditorTools
{
    // 맵 검증기 창
    public class MapValidatorWindow : EditorWindow
    {
        private Vector2 _scroll;
        private bool _showSettings = true;
        private ValidationReport _report;
        private readonly Dictionary<string, bool> _foldouts = new Dictionary<string, bool>();

        // 씬 뷰 표시
        private static CaseRecord _highlightCase;
        private static string _highlightScenePath;

        [MenuItem("PIONEER/맵 검증기")]
        public static void Open()
        {
            GetWindow<MapValidatorWindow>("맵 검증기").Show();
        }

        private void OnEnable()
        {
            _report = MapValidatorRunner.LoadReport();
            MapValidatorRunner.Changed += HandleChanged;
            SceneView.duringSceneGui += DrawSceneHighlight;
        }

        private void OnDisable()
        {
            MapValidatorRunner.Changed -= HandleChanged;
            SceneView.duringSceneGui -= DrawSceneHighlight;
        }

        private void HandleChanged()
        {
            _report = MapValidatorRunner.LoadReport();
            Repaint();
        }

        // 진행 중에는 진행 문구를 계속 갱신한다
        private void OnInspectorUpdate()
        {
            if (MapValidatorRunner.IsRunning) Repaint();
        }

        private void OnGUI()
        {
            MapValidatorSettings settings = MapValidatorSettings.instance;
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            bool running = MapValidatorRunner.IsRunning;
            using (new EditorGUI.DisabledScope(running))
            {
                _showSettings = EditorGUILayout.Foldout(_showSettings, "설정", true);
                if (_showSettings) DrawSettings(settings);
            }

            EditorGUILayout.Space();
            DrawControls(settings, running);
            EditorGUILayout.Space();
            DrawReport();

            EditorGUILayout.EndScrollView();
        }

        // ── 설정 ─────────────────────────────────────────────────────────

        private void DrawSettings(MapValidatorSettings settings)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("검증할 맵 씬 (여기에 넣은 씬만 검증합니다)", EditorStyles.boldLabel);

            List<string> guids = settings.TargetSceneGuids;
            for (int i = 0; i < guids.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                SceneAsset current = LoadScene(guids[i]);
                SceneAsset picked = (SceneAsset)EditorGUILayout.ObjectField(current, typeof(SceneAsset), false);
                if (picked != current) guids[i] = picked != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(picked)) : string.Empty;
                if (GUILayout.Button("−", GUILayout.Width(24)))
                {
                    guids.RemoveAt(i);
                    i--;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("빈 칸 추가")) guids.Add(string.Empty);
            if (GUILayout.Button("지금 열린 씬 추가"))
            {
                string path = EditorSceneManager.GetActiveScene().path;
                string guid = string.IsNullOrEmpty(path) ? string.Empty : AssetDatabase.AssetPathToGUID(path);
                if (!string.IsNullOrEmpty(guid) && !guids.Contains(guid)) guids.Add(guid);
            }
            EditorGUILayout.EndHorizontal();
            DrawDropArea(guids);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("시뮬레이터", EditorStyles.boldLabel);
            settings.UseSimulator = EditorGUILayout.Toggle(new GUIContent("시뮬레이터로 탐색", "모든 경우를 시뮬레이터로 탐색하고, 정답과 무작위 경우만 Unity 물리로 다시 확인합니다. 끄면 Unity 물리로 탐색합니다."), settings.UseSimulator);
            using (new EditorGUI.DisabledScope(!settings.UseSimulator))
            {
                settings.SimMaxRuns = EditorGUILayout.IntField(new GUIContent("시뮬레이터 런 한도(맵당)", "이만큼 실행해도 끝나지 않으면 '판정 불가'로 끝냅니다."), settings.SimMaxRuns);
                settings.RandomCheckCount = EditorGUILayout.IntField(new GUIContent("무작위 물리 재검증 수", "정답 외에 무작위로 골라 Unity 물리로 다시 확인할 경우 수"), settings.RandomCheckCount);
                settings.RandomSeed = EditorGUILayout.IntField(new GUIContent("무작위 시드", "같은 시드면 같은 경우를 고릅니다 (로그에 남습니다)."), settings.RandomSeed);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("탐색", EditorStyles.boldLabel);
            settings.MaxRuns = EditorGUILayout.IntField(new GUIContent("물리 탐색 런 한도(맵당)", "시뮬레이터를 쓰지 못할 때 Unity 물리 탐색의 한도입니다. 이만큼 실행해도 끝나지 않으면 '판정 불가'로 끝냅니다."), settings.MaxRuns);
            settings.MaxCells = EditorGUILayout.IntField(new GUIContent("이동 상한(칸)", "공이 이만큼 이동해도 끝나지 않으면 '미종료'(실패)로 봅니다."), settings.MaxCells);
            settings.TimeScale = EditorGUILayout.Slider(new GUIContent("가속 배율", "고정 스텝은 그대로라 결과는 실제 속도와 같습니다."), settings.TimeScale, 1f, 100f);
            settings.StopAtSecondSolution = EditorGUILayout.Toggle(new GUIContent("정답 2개째에서 멈춤", "불통과가 확정되면 바로 멈춥니다. 끄면 모든 정답을 찾습니다."), settings.StopAtSecondSolution);
            settings.DeterminismRepeats = EditorGUILayout.IntField(new GUIContent("결정성 반복 횟수", "NFR: 같은 배치 N회 런 결과 일치"), settings.DeterminismRepeats);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Use case", EditorStyles.boldLabel);
            settings.RunInGameUseCases = EditorGUILayout.Toggle("인게임 use case (맵마다)", settings.RunInGameUseCases);
            settings.RunTitleUseCases = EditorGUILayout.Toggle("UI use case (Title 씬)", settings.RunTitleUseCases);
            using (new EditorGUI.DisabledScope(!settings.RunTitleUseCases))
            {
                SceneAsset title = LoadScene(settings.TitleSceneGuid);
                SceneAsset pickedTitle = (SceneAsset)EditorGUILayout.ObjectField("Title 씬", title, typeof(SceneAsset), false);
                if (pickedTitle != title) settings.TitleSceneGuid = pickedTitle != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(pickedTitle)) : string.Empty;
                EditorGUILayout.HelpBox("UI 검사는 위 목록의 맵 씬으로만 인게임에 들어갑니다. progress.json과 볼륨 설정은 검사 뒤 원래대로 되돌립니다.", MessageType.None);
            }

            EditorGUILayout.Space();
            settings.LogPath = EditorGUILayout.TextField(new GUIContent("로그 파일", "상대 경로는 프로젝트 폴더 기준"), settings.LogPath);

            if (EditorGUI.EndChangeCheck()) settings.SaveSettings();
        }

        // 씬 에셋을 여러 개 끌어다 놓을 수 있는 영역
        private static void DrawDropArea(List<string> guids)
        {
            Rect area = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            GUI.Box(area, "여기에 씬을 끌어다 놓으세요", EditorStyles.helpBox);
            Event current = Event.current;
            if (!area.Contains(current.mousePosition)) return;
            if (current.type != EventType.DragUpdated && current.type != EventType.DragPerform) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (Object dragged in DragAndDrop.objectReferences)
                {
                    if (!(dragged is SceneAsset)) continue;
                    string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(dragged));
                    if (!guids.Contains(guid)) guids.Add(guid);
                }
                GUI.changed = true;
            }
            current.Use();
        }

        // ── 실행 ─────────────────────────────────────────────────────────

        private void DrawControls(MapValidatorSettings settings, bool running)
        {
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(running || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("검증 시작", GUILayout.Height(28))) MapValidatorRunner.StartValidation(settings);
            }
            using (new EditorGUI.DisabledScope(!running))
            {
                if (GUILayout.Button("중지", GUILayout.Height(28), GUILayout.Width(80))) MapValidatorRunner.RequestStop();
            }
            if (GUILayout.Button("testLog 열기", GUILayout.Height(28), GUILayout.Width(110)))
            {
                string path = TestLogWriter.ResolvePath(settings.LogPath);
                if (File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
                else EditorUtility.DisplayDialog("맵 검증", "아직 로그 파일이 없습니다.", "확인");
            }
            EditorGUILayout.EndHorizontal();

            if (MapValidatorRunner.TryGetProgress(out int index, out int count, out string sceneName))
            {
                string progress = SessionState.GetString(ValidationPaths.ProgressKey, string.Empty);
                EditorGUILayout.HelpBox($"진행 중: 작업 {Mathf.Min(index + 1, count)}/{count} ({sceneName})\n{progress}", MessageType.Info);
            }
        }

        // ── 결과 ─────────────────────────────────────────────────────────

        private void DrawReport()
        {
            if (_report == null)
            {
                EditorGUILayout.HelpBox("아직 검증 결과가 없습니다.", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField($"마지막 검증: {_report.StartedAt} ~ {_report.FinishedAt}{(_report.Aborted ? " (중지됨)" : string.Empty)}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(_report.SettingsSummary, EditorStyles.wordWrappedMiniLabel);

            foreach (ValidationResult result in _report.Results)
            {
                if (result.Kind == ValidationJobKind.Map) DrawMapResult(result);
                else DrawUiResult(result);
            }
        }

        private void DrawMapResult(ValidationResult result)
        {
            Color previous = GUI.color;
            GUI.color = VerdictColor(result.Verdict);
            string key = "map:" + result.ScenePath;
            bool open = Foldout(key, $"[{result.Verdict}] {result.SceneName} — 정답 {result.SolutionCount}개, 런 {result.RunCount}회");
            GUI.color = previous;
            if (!open) return;

            EditorGUI.indentLevel++;
            if (!string.IsNullOrEmpty(result.VerdictReason)) EditorGUILayout.LabelField(result.VerdictReason, EditorStyles.wordWrappedLabel);
            if (!string.IsNullOrEmpty(result.Error)) EditorGUILayout.HelpBox(result.Error, MessageType.Error);
            var inventory = new List<string>();
            foreach (InventoryRecord item in result.Inventory) inventory.Add($"{item.TileName} ×{item.Count}");
            EditorGUILayout.LabelField("배치 오브젝트", inventory.Count > 0 ? string.Join(", ", inventory) : "없음");
            EditorGUILayout.LabelField("스폰 칸", result.SpawnCell ?? "-");
            if (!string.IsNullOrEmpty(result.SearchEngine))
            {
                EditorGUILayout.LabelField("탐색", $"{result.SearchEngine}, 런 {result.SimRunCount:N0}회, {result.SimSeconds:0.0}초");
                EditorGUILayout.LabelField("물리 재검증", $"{result.CheckedCases.Count}개 (무작위 {result.RandomRequested}개 요청, 시드 {result.RandomSeed}), 불일치 {result.Mismatches.Count}개");
            }
            else if (!string.IsNullOrEmpty(result.SimFallbackReason))
            {
                EditorGUILayout.HelpBox("Unity 물리로 탐색함: " + result.SimFallbackReason, MessageType.Info);
            }

            if (result.Mismatches.Count > 0)
            {
                Color warn = GUI.color;
                GUI.color = new Color(1f, 0.6f, 0.6f);
                EditorGUILayout.LabelField($"시뮬레이터 불일치 ({result.Mismatches.Count}개)", EditorStyles.boldLabel);
                GUI.color = warn;
                foreach (CaseRecord record in result.Mismatches) DrawCase(result, record, true);
            }

            EditorGUILayout.LabelField($"정답 ({result.Solutions.Count}개)", EditorStyles.boldLabel);
            if (result.Solutions.Count == 0) EditorGUILayout.LabelField("없음");
            foreach (CaseRecord record in result.Solutions) DrawCase(result, record, false);

            if (result.NearMisses.Count > 0 && Foldout(key + ":near", $"근접 실패 ({result.NearMisses.Count}개, 별 많은 순)"))
            {
                foreach (CaseRecord record in result.NearMisses) DrawCase(result, record, true);
            }

            if (result.CheckedCases.Count > 0 && Foldout(key + ":checked", $"물리 재검증한 경우 ({result.CheckedCases.Count}개)"))
            {
                foreach (CaseRecord record in result.CheckedCases) DrawCase(result, record, true);
            }

            if (result.SimNotes.Count > 0 && Foldout(key + ":notes", $"시뮬레이터 참고 ({result.SimNotes.Count}개)"))
            {
                foreach (string note in result.SimNotes) EditorGUILayout.LabelField(note, EditorStyles.wordWrappedMiniLabel);
            }

            if (result.UseCases.Count > 0 && Foldout(key + ":uc", $"Use case ({TestLogWriter.Summarize(result.UseCases)})"))
                DrawUseCases(result.UseCases);

            if (!string.IsNullOrEmpty(result.SimCasesPath))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"시뮬레이터가 실행한 모든 경우 {result.SimRunCount:N0}개는 파일에 있습니다.", EditorStyles.miniLabel);
                if (GUILayout.Button("열기", GUILayout.Width(48)))
                {
                    if (File.Exists(result.SimCasesPath)) EditorUtility.OpenWithDefaultApp(result.SimCasesPath);
                    else EditorUtility.DisplayDialog("맵 검증", "경우 목록 파일이 없습니다.", "확인");
                }
                EditorGUILayout.EndHorizontal();
            }
            else EditorGUILayout.LabelField($"전체 배치 경우 {result.AllCases.Count}개는 testLog.txt에 있습니다.", EditorStyles.miniLabel);
            EditorGUI.indentLevel--;
        }

        private void DrawUiResult(ValidationResult result)
        {
            if (!Foldout("ui:" + result.ScenePath, $"[UI use case] {result.SceneName} — {TestLogWriter.Summarize(result.UseCases)}")) return;
            EditorGUI.indentLevel++;
            if (!string.IsNullOrEmpty(result.Error)) EditorGUILayout.HelpBox(result.Error, MessageType.Error);
            DrawUseCases(result.UseCases);
            EditorGUI.indentLevel--;
        }

        private static void DrawUseCases(List<UseCaseResult> useCases)
        {
            foreach (UseCaseResult item in useCases)
            {
                Color previous = GUI.color;
                GUI.color = item.Status == CheckStatus.Pass ? new Color(0.6f, 1f, 0.6f)
                    : item.Status == CheckStatus.Fail ? new Color(1f, 0.6f, 0.6f) : new Color(1f, 0.95f, 0.6f);
                EditorGUILayout.LabelField($"[{item.Status}] {item.Group} / {item.UseCase}", item.Check, EditorStyles.wordWrappedLabel);
                GUI.color = previous;
                if (!string.IsNullOrEmpty(item.Detail)) EditorGUILayout.LabelField(" ", item.Detail, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private static void DrawCase(ValidationResult result, CaseRecord record, bool withResult)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(TestLogWriter.CaseLine(record, withResult), EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("씬에 표시", GUILayout.Width(72))) Highlight(result.ScenePath, record);
            using (new EditorGUI.DisabledScope(MapValidatorRunner.IsRunning || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("재생", GUILayout.Width(48))) MapValidatorRunner.StartReplay(result.ScenePath, record);
            }
            EditorGUILayout.EndHorizontal();
        }

        private bool Foldout(string key, string label)
        {
            _foldouts.TryGetValue(key, out bool open);
            open = EditorGUILayout.Foldout(open, label, true);
            _foldouts[key] = open;
            return open;
        }

        private static Color VerdictColor(string verdict)
        {
            if (verdict == MapVerdict.Pass) return new Color(0.6f, 1f, 0.6f);
            if (verdict == MapVerdict.Undecided || verdict == MapVerdict.SimMismatch) return new Color(1f, 0.95f, 0.6f);
            return new Color(1f, 0.6f, 0.6f);
        }

        private static SceneAsset LoadScene(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        // ── 씬 뷰 표시 ───────────────────────────────────────────────────

        // 배치 경우를 씬 뷰에 표시한다 (그 씬이 열려 있지 않으면 연다)
        private static void Highlight(string scenePath, CaseRecord record)
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != scenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
            _highlightCase = record;
            _highlightScenePath = scenePath;
            SceneView.RepaintAll();
        }

        private static void DrawSceneHighlight(SceneView view)
        {
            if (_highlightCase == null || EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != _highlightScenePath) return;
            MapRoot map = Object.FindFirstObjectByType<MapRoot>();
            Grid grid = map != null ? map.GetComponentInChildren<Grid>() : null;
            if (grid == null && map != null) grid = map.GetComponentInParent<Grid>();
            if (grid == null) return;

            Handles.BeginGUI();
            GUI.Label(new Rect(10f, 10f, 520f, 20f),
                $"맵 검증기: 경우 #{_highlightCase.Index} — 출발 {_highlightCase.Direction} ({_highlightCase.Placements.Count}개 배치)",
                EditorStyles.whiteBoldLabel);
            Handles.EndGUI();

            foreach (PlacementRecord placement in _highlightCase.Placements)
            {
                Vector3 min = grid.CellToWorld(placement.Cell);
                Vector3 size = grid.cellSize;
                Vector3[] corners =
                {
                    min, min + new Vector3(size.x, 0f, 0f), min + new Vector3(size.x, size.y, 0f), min + new Vector3(0f, size.y, 0f),
                };
                Color fill = placement.Interacted || _highlightCase.IsSolution ? new Color(1f, 0.55f, 0.15f, 0.35f) : new Color(0.6f, 0.6f, 0.6f, 0.3f);
                Handles.DrawSolidRectangleWithOutline(corners, fill, new Color(1f, 0.45f, 0.1f, 1f));
                Handles.Label(grid.GetCellCenterWorld(placement.Cell), $"{placement.TileName}\n({placement.X},{placement.Y})", EditorStyles.whiteMiniLabel);
            }
        }
    }
}
#endif