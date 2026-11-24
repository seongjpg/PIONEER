// 역할: 맵 검증기의 작업 지시와 결과를 담는 직렬화 데이터다. 에디터 창과 플레이 모드 세션이 JSON 파일로 주고받는다.
// 의존: 없음 (JsonUtility로 직렬화)
// 비고: 에디터 전용이며 빌드에는 포함되지 않는다. 칸 좌표는 Vector3Int 대신 X·Y·Z 정수로 담는다.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.Validation
{
    // 플레이 모드 한 번에 할 일의 종류
    public enum ValidationJobKind
    {
        Map,      // 맵 씬 하나: 정답 탐색 + 인게임 use case
        TitleUI,  // Title 씬: 타이틀·설정·맵 선택·진행도 저장 use case
        Replay,   // 고른 배치를 실제 속도로 재생 (검증 아님)
    }

    // 검사 결과 상태 (testLog·창에 그대로 표시)
    public static class CheckStatus
    {
        public const string Pass = "통과";
        public const string Fail = "불통과";
        public const string Skip = "건너뜀";
        public const string Manual = "수동 확인";
    }

    // 맵 판정
    public static class MapVerdict
    {
        public const string Pass = "통과";
        public const string NoSolution = "불통과 (정답 없음)";
        public const string MultipleSolutions = "불통과 (정답 2개 이상)";
        public const string Undecided = "판정 불가 (탐색 한도 도달)";
        public const string Error = "오류";
    }

    // 런 결과 종류
    public static class RunOutcome
    {
        public const string Clear = "클리어";
        public const string Died = "사망";
        public const string Timeout = "미종료";
    }

    // 플레이 모드 세션에 넘기는 작업 지시
    [Serializable]
    public class ValidationJob
    {
        public ValidationJobKind Kind;
        public string ScenePath;
        public string SceneName;
        public string ResultPath;
        public string ProgressKey;

        // 탐색 설정
        public int MaxRuns = 20000;
        public int MaxCells = 2000;
        public float TimeScale = 100f;
        public int DeterminismRepeats = 10;
        public bool StopAtSecondSolution;
        public bool RunInGameUseCases = true;

        // Title UI 작업: 진입해도 되는 맵 씬 이름(지정 씬만)과 그 맵의 정답
        public List<string> AllowedMapScenes = new List<string>();
        public List<CaseRecord> KnownSolutions = new List<CaseRecord>();

        // 재생 작업
        public CaseRecord ReplayCase;
    }

    // 배치 오브젝트 하나의 위치와 종류
    [Serializable]
    public class PlacementRecord
    {
        public int X;
        public int Y;
        public int Z;
        public string TileName;
        public bool Interacted;

        public Vector3Int Cell => new Vector3Int(X, Y, Z);

        public static PlacementRecord Create(Vector3Int cell, string tileName, bool interacted = false)
        {
            return new PlacementRecord { X = cell.x, Y = cell.y, Z = cell.z, TileName = tileName, Interacted = interacted };
        }

        public override string ToString()
        {
            return $"{TileName}@({X},{Y})";
        }
    }

    // 배치 경우 하나(출발 방향 + 배치)와 그 런 결과
    [Serializable]
    public class CaseRecord
    {
        public int Index;
        public string SceneName;
        public string Direction;
        public List<PlacementRecord> Placements = new List<PlacementRecord>();
        public string Outcome;
        public int Stars;
        public float CellsTravelled;
        public bool AllInteracted;
        public bool IsSolution;
        public string Note;

        // 배치만 문자열로 (정답 비교·로그용)
        public string PlacementText()
        {
            if (Placements == null || Placements.Count == 0) return "(배치 없음)";
            var parts = new List<string>();
            foreach (PlacementRecord placement in Placements) parts.Add(placement.ToString());
            return string.Join(", ", parts);
        }
    }

    // 배치 오브젝트 종류와 제공 개수
    [Serializable]
    public class InventoryRecord
    {
        public string TileName;
        public int Count;
    }

    // use case 검사 한 줄
    [Serializable]
    public class UseCaseResult
    {
        public string Group;
        public string UseCase;
        public string Check;
        public string Status;
        public string Detail;
    }

    // 작업 하나의 결과 (맵 또는 Title UI)
    [Serializable]
    public class ValidationResult
    {
        public ValidationJobKind Kind;
        public string SceneName;
        public string ScenePath;
        public string Verdict;
        public string VerdictReason;
        public string Error;
        public bool SearchCompleted;
        public int RunCount;
        public int SolutionCount;
        public string SpawnCell;
        public double ElapsedSeconds;
        public List<InventoryRecord> Inventory = new List<InventoryRecord>();
        public List<CaseRecord> Solutions = new List<CaseRecord>();
        public List<CaseRecord> NearMisses = new List<CaseRecord>();
        public List<CaseRecord> AllCases = new List<CaseRecord>();
        public List<UseCaseResult> UseCases = new List<UseCaseResult>();

        // Title UI: 종료 직전 설정이 저장됐는지 에디터가 플레이 모드 종료 후 확인할 기대값
        public bool ExpectQuitSave;
        public float ExpectedMasterVolume;
        public float ExpectedSfxVolume;
        public float ExpectedBgmVolume;

        public void AddUseCase(string group, string useCase, string check, string status, string detail = "")
        {
            UseCases.Add(new UseCaseResult { Group = group, UseCase = useCase, Check = check, Status = status, Detail = detail });
        }

        public void AddUseCase(string group, string useCase, string check, bool passed, string detail = "")
        {
            AddUseCase(group, useCase, check, passed ? CheckStatus.Pass : CheckStatus.Fail, detail);
        }
    }

    // 방향 표기 (게임의 출발 방향 회전 순서: 아래 → 왼쪽 → 위 → 오른쪽)
    public static class DirectionNames
    {
        public static readonly Vector2Int[] All = { Vector2Int.down, Vector2Int.left, Vector2Int.up, Vector2Int.right };

        public static string ToName(Vector2Int direction)
        {
            if (direction == Vector2Int.down) return "아래";
            if (direction == Vector2Int.left) return "왼쪽";
            if (direction == Vector2Int.up) return "위";
            if (direction == Vector2Int.right) return "오른쪽";
            return direction.ToString();
        }

        public static Vector2Int FromName(string name)
        {
            switch (name)
            {
                case "왼쪽": return Vector2Int.left;
                case "위": return Vector2Int.up;
                case "오른쪽": return Vector2Int.right;
                default: return Vector2Int.down;
            }
        }
    }

    // 작업·진행 상황을 주고받는 경로와 키
    public static class ValidationPaths
    {
        public const string JobKey = "Pioneer.MapValidator.Job";
        public const string ProgressKey = "Pioneer.MapValidator.Progress";

        // 프로젝트의 Library/MapValidator 폴더 (버전 관리에서 빠지는 위치)
        public static string WorkFolder
        {
            get
            {
                string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
                return System.IO.Path.Combine(projectRoot, "Library", "MapValidator");
            }
        }
    }
}
#endif