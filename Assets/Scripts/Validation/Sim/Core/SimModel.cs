// 역할: 시뮬레이터가 쓰는 맵 모델·탐색 요청·탐색 결과 데이터.
// 의존: 없음 (순수 C#, UnityEngine 미참조)
// 비고: 직렬화 호환을 위해 public 필드·List·enum(정수)·[Serializable] 클래스만 쓴다. null 참조 필드를 두지 않는다(JsonUtility 제약).
//       좌표는 월드 좌표(float)와 칸 좌표(int)를 함께 쓴다. 칸 중앙 = Origin + (칸 + 0.5) × CellSize.
using System;
using System.Collections.Generic;

namespace Pioneer.Validation.Sim
{
    // 오브젝트 종류 (게임 스크립트 하나에 하나씩 대응)
    public enum SimKind
    {
        Unknown = 0,
        Wall = 1,            // WallObject
        Border = 2,          // BorderObject (사망)
        Star = 3,            // StarObject
        Switch = 4,          // SwitchObject
        Forge = 5,           // ForgeObject
        Rotate90 = 6,        // Rotate90Object
        RotateReflector = 7, // RotateReflector
        Portal = 8,          // PortalObject
        Pipe = 9,            // PipeObject
        Laser = 10,          // LaserObject
        Shift = 11,          // ShiftBlockObject
        Toggle = 12,         // ToggleBlockObject
        Breakable = 13,      // BreakableWallObject
        Wind = 14,           // WindObject (선풍기 본체)
        WindCell = 15,       // WindCellObject
        Shooter = 16,        // ShootingBlockObject
        Trigger = 17,        // Trigger
    }

    // 콜라이더 모양 종류
    public enum SimShapeType
    {
        None = 0,
        Box = 1,     // 축 정렬 사각형 (R > 0이면 모서리가 둥근 사각형)
        Circle = 2,
    }

    // 콜라이더가 꺼지는 조건 (게임 스크립트가 collider.enabled를 바꾸는 콜라이더만 해당)
    public enum SimGate
    {
        Always = 0,  // 항상 켜짐 (오브젝트가 활성일 때)
        State = 1,   // 상태에 따라 꺼짐: 별(획득), 파괴 벽(파괴), 토글(통과 상태), 트리거(해제)
    }

    // 콜라이더 하나. 위치는 기준점(오브젝트 칸 중앙, 빔·바람 결이면 그 칸 중앙)에서의 오프셋이다
    [Serializable]
    public class SimShape
    {
        public SimShapeType Type;
        public float CX;
        public float CY;
        public float HX;        // 사각형 반너비 (모서리 반지름 제외)
        public float HY;        // 사각형 반높이
        public float R;         // 원 반지름 또는 사각형 모서리 반지름
        public bool IsTrigger;
        public bool OnSelf;     // 콜라이더가 오브젝트 스크립트와 같은 GameObject에 있는지 (공의 OnTriggerEnter2D가 TryGetComponent로 찾는 대상)
        public SimGate Gate;
        public bool BallIgnores; // 레이어 충돌 행렬·IgnoreCollision으로 공과 접촉하지 않음

        public SimShape Clone()
        {
            return (SimShape)MemberwiseClone();
        }
    }

    // 오브젝트 하나 (맵 오브젝트, 배치 오브젝트 원형, 트리거 내부 오브젝트)
    [Serializable]
    public class SimObjectDef
    {
        public SimKind Kind;
        public string Name = string.Empty;
        public int X;
        public int Y;
        public int ParentIndex = -1;   // 트리거 내부 오브젝트면 트리거의 번호 (같은 목록 기준)
        public int ContentIndex = -1;  // 트리거면 내부 오브젝트의 번호 (같은 목록 기준)
        public bool Active = true;     // GameObject 활성 여부 (트리거 내부 오브젝트는 잠금 중 비활성)
        public List<SimShape> Shapes = new List<SimShape>();

        // 종류별 값
        public int DirX;               // 레이저·선풍기·바람 칸·시프트 방향, 파이프 출구 방향
        public int DirY;
        public int Index;              // 스위치 번호, 레이저·시프트·토글의 스위치 번호, 포탈·파이프 연결 번호
        public bool On;                // 스위치·토글·레이저·시프트의 켜짐
        public bool Slash;             // 반사판 모양 (true = /)
        public int MaxHits;            // 파괴 벽
        public int Hits;
        public bool Broken;
        public int Material;           // 단조 블록이 바꾸는 재질 (BallMaterial 정수)
        public int RequiredSides;      // 트리거 필요한 면 (Trigger.Sides)
        public int ActiveSides;
        public bool Collected;         // 별
        public bool HasHome;           // 시프트 원래 칸
        public int HomeX;
        public int HomeY;

        // 레이저 빔 (빔 칸 중앙 기준 모양, 칸 한 개당 빔 하나)
        public SimShape BeamShape = new SimShape();
        public bool BeamKills = true;  // 빔 콜라이더가 LaserBeam 스크립트와 같은 GameObject에 있는지
        public float BeamStepX;        // 빔 k번째 중앙 = 레이저 위치 + 빔 간격 × k
        public float BeamStepY;

        // 선풍기 바람 결 (결 칸 중앙 기준 모양)
        public SimShape LaneShape = new SimShape();

        // 발사 블록
        public float ShooterCenterX;   // 블록 콜라이더 bounds 중앙 (칸 중앙 기준)
        public float ShooterCenterY;
        public float ShooterExtentX;   // 블록 콜라이더 bounds 반크기
        public float ShooterExtentY;
        public float ProjectileRadius;      // 실제 발사체 콜라이더 반지름 (크기 반영)
        public float ProjectileSpawnRadius; // 생성 위치 계산에 쓰는 프리팹 콜라이더 반지름 (ShootingBlockObject가 크기 없이 쓴다)
        public float ProjectileOffsetX; // 발사체 원 콜라이더 오프셋 (발사체 위치 기준)
        public float ProjectileOffsetY;
        public float ProjectileSpeed;  // 초당 칸
        public bool HasProjectile;     // 발사체 프리팹이 있는지

        public SimObjectDef Clone()
        {
            var copy = (SimObjectDef)MemberwiseClone();
            copy.Shapes = new List<SimShape>();
            foreach (SimShape shape in Shapes) copy.Shapes.Add(shape.Clone());
            copy.BeamShape = BeamShape.Clone();
            copy.LaneShape = LaneShape.Clone();
            return copy;
        }
    }

    // 배치 오브젝트 종류 하나와 개수. 원형은 Templates[TemplateIndex] (내부 오브젝트가 있으면 ContentIndex로 이어진다)
    [Serializable]
    public class SimPlaceable
    {
        public string TileName = string.Empty;
        public int Count;
        public int TemplateIndex = -1;
    }

    // 맵 전체 모델
    [Serializable]
    public class SimMap
    {
        public int Version = 1;
        public string SceneName = string.Empty;
        public int RequiredStarCount = 3;

        // 격자
        public float OriginX;
        public float OriginY;
        public float CellSizeX = 1f;
        public float CellSizeY = 1f;
        public int MinX;               // MapGrid.CellBounds (Max는 포함하지 않음)
        public int MinY;
        public int MaxX;
        public int MaxY;
        public int TileMinX;           // 오브젝트 Tilemap.cellBounds (레이저 빔 길이에 쓰인다)
        public int TileMinY;
        public int TileMaxX;
        public int TileMaxY;
        public int SpawnX;
        public int SpawnY;
        public List<int> PlaceableCells = new List<int>(); // x0, y0, x1, y1, ... (배치 가능 칸)

        // 물리
        public float FixedDeltaTime = 0.02f;
        public float ContactSkin;      // 두 콜라이더가 닿았다고 보는 추가 거리 (Physics2D 실제 값으로 보정)

        // 공
        public float BallCellsPerSecond = 7.5f;
        public int DeathSteps = 25;
        public SimShape BallShape = new SimShape();
        public bool BallIsTrigger = true;

        // 오브젝트 (MapRoot 등록 순서 그대로) 와 배치 오브젝트
        public List<SimObjectDef> Objects = new List<SimObjectDef>();
        public List<SimPlaceable> Placeables = new List<SimPlaceable>();
        public List<SimObjectDef> Templates = new List<SimObjectDef>();
    }

    // 탐색 요청
    [Serializable]
    public class SimSearchRequest
    {
        public int MaxRuns = 2000000;
        public int MaxCells = 2000;
        public bool StopAtSecondSolution;
        public int RandomCount = 100;
        public int RandomSeed = 12345;
        public int NearMissCount = 20;
        public string CasesPath = string.Empty;   // 실행한 모든 경우를 한 줄씩 쓸 파일 (비우면 쓰지 않음)
    }

    // 배치 하나 (결과용)
    [Serializable]
    public class SimPlacement
    {
        public int X;
        public int Y;
        public string TileName = string.Empty;
        public bool Interacted;
    }

    // 실행한 경우 하나 (결과용)
    [Serializable]
    public class SimCase
    {
        public int Index;
        public int Direction;           // 0 아래, 1 왼쪽, 2 위, 3 오른쪽 (게임의 출발 방향 순서)
        public List<SimPlacement> Placements = new List<SimPlacement>();
        public string Outcome = string.Empty;
        public int Stars;
        public float CellsTravelled;
        public bool AllInteracted;
        public bool IsSolution;
        public bool EndedByLoop;        // 같은 상태 반복이나 맵 밖 이탈로 미종료를 일찍 판단함
        public int SimultaneousEnters;  // 한 스텝에 공이 여러 콜라이더에 동시에 들어간 횟수 (Unity 콜백 순서에 따라 결과가 달라질 수 있음)
        public string Note = string.Empty;
    }

    // 탐색 결과
    [Serializable]
    public class SimSearchResult
    {
        public bool Completed;
        public bool LimitHit;
        public bool StoppedEarly;
        public bool Cancelled;
        public int RunCount;
        public int SolutionCount;
        public int SimultaneousEnterRuns;
        public double ElapsedSeconds;
        public string Error = string.Empty;
        public List<SimCase> Solutions = new List<SimCase>();
        public List<SimCase> NearMisses = new List<SimCase>();
        public List<SimCase> RandomCases = new List<SimCase>();
        public List<SimCase> DeathCases = new List<SimCase>();   // 이동이 가장 짧은 사망 경우 (실패 판정 use case용)
        public List<string> Notes = new List<string>();
    }

    // 출발 방향 순서와 이름
    public static class SimDirections
    {
        public static readonly int[] X = { 0, -1, 0, 1 };
        public static readonly int[] Y = { -1, 0, 1, 0 };
        public static readonly string[] Names = { "아래", "왼쪽", "위", "오른쪽" };
    }

    // 결과 이름 (ValidationModels.RunOutcome과 같은 문자열)
    public static class SimOutcome
    {
        public const string Clear = "클리어";
        public const string Died = "사망";
        public const string Timeout = "미종료";
    }
}
