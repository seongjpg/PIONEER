// 역할: 맵 검증기 설정(검증할 씬 목록, Title 씬, 탐색 한도 등)을 프로젝트 설정 파일에 저장한다.
// 의존: UnityEditor(ScriptableSingleton·FilePath·AssetDatabase)
// 비고: ProjectSettings/PioneerMapValidator.asset에 저장되므로 Git으로 팀과 공유된다.
//       씬은 경로가 바뀌어도 따라가도록 GUID로 저장한다. 검증기는 여기에 지정한 씬만 연다(프로젝트 전체 씬을 찾지 않는다).
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pioneer.Validation.EditorTools
{
    // 맵 검증기 설정
    [FilePath("ProjectSettings/PioneerMapValidator.asset", FilePathAttribute.Location.ProjectFolder)]
    public class MapValidatorSettings : ScriptableSingleton<MapValidatorSettings>
    {
        [SerializeField] private List<string> _targetSceneGuids = new List<string>();
        [SerializeField] private string _titleSceneGuid = string.Empty;
        [SerializeField] private bool _runInGameUseCases = true;
        [SerializeField] private bool _runTitleUseCases = true;
        [SerializeField] private int _maxRuns = 20000;
        [SerializeField] private int _maxCells = 2000;
        [SerializeField] private float _timeScale = 100f;
        [SerializeField] private int _determinismRepeats = 10;
        [SerializeField] private bool _stopAtSecondSolution;
        [SerializeField] private string _logPath = "testLog.txt";
        [SerializeField] private bool _useSimulator = true;
        [SerializeField] private int _simMaxRuns = 2000000;
        [SerializeField] private int _randomCheckCount = 100;
        [SerializeField] private int _randomSeed = 12345;

        public List<string> TargetSceneGuids => _targetSceneGuids;
        public string TitleSceneGuid { get => _titleSceneGuid; set => _titleSceneGuid = value ?? string.Empty; }
        public bool RunInGameUseCases { get => _runInGameUseCases; set => _runInGameUseCases = value; }
        public bool RunTitleUseCases { get => _runTitleUseCases; set => _runTitleUseCases = value; }
        public int MaxRuns { get => _maxRuns; set => _maxRuns = Mathf.Max(1, value); }
        public int MaxCells { get => _maxCells; set => _maxCells = Mathf.Max(1, value); }
        public float TimeScale { get => _timeScale; set => _timeScale = Mathf.Clamp(value, 1f, 100f); }
        public int DeterminismRepeats { get => _determinismRepeats; set => _determinismRepeats = Mathf.Max(2, value); }
        public bool StopAtSecondSolution { get => _stopAtSecondSolution; set => _stopAtSecondSolution = value; }
        public string LogPath { get => _logPath; set => _logPath = string.IsNullOrWhiteSpace(value) ? "testLog.txt" : value; }
        public bool UseSimulator { get => _useSimulator; set => _useSimulator = value; }
        public int SimMaxRuns { get => _simMaxRuns; set => _simMaxRuns = Mathf.Max(1, value); }
        public int RandomCheckCount { get => _randomCheckCount; set => _randomCheckCount = Mathf.Max(0, value); }
        public int RandomSeed { get => _randomSeed; set => _randomSeed = value; }

        // 지정한 씬의 경로 목록 (지워진 씬은 빠진다)
        public List<string> GetTargetScenePaths()
        {
            var paths = new List<string>();
            foreach (string guid in _targetSceneGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path) && path.EndsWith(".unity") && !paths.Contains(path)) paths.Add(path);
            }
            return paths;
        }

        public string GetTitleScenePath()
        {
            string path = string.IsNullOrEmpty(_titleSceneGuid) ? string.Empty : AssetDatabase.GUIDToAssetPath(_titleSceneGuid);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".unity") ? path : string.Empty;
        }

        public void SaveSettings()
        {
            Save(true);
        }
    }
}
#endif