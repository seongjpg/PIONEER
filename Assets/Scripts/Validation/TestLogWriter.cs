// 역할: 검증 결과 전체를 사람이 읽는 텍스트(testLog.txt)로 쓴다. 요약 → 맵별 판정·정답·근접 실패·use case → 실행한 모든 배치 경우 순서다.
// 의존: ValidationReport·ValidationResult·CaseRecord·UseCaseResult
// 비고: 경로가 상대 경로면 프로젝트 폴더(Assets의 상위) 기준이다. 배치는 배치 오브젝트의 위치(칸 좌표)와 종류만 적는다.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Pioneer.Validation.EditorTools
{
    // testLog.txt 작성기
    public static class TestLogWriter
    {
        public static string ResolvePath(string path)
        {
            if (Path.IsPathRooted(path)) return path;
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(projectRoot ?? string.Empty, path);
        }

        public static void Write(string path, ValidationReport report)
        {
            var log = new StringBuilder();
            log.AppendLine("Pioneer 맵 검증 로그");
            log.AppendLine($"시작 {report.StartedAt} / 끝 {report.FinishedAt}{(report.Aborted ? " (중지됨)" : string.Empty)}");
            log.AppendLine($"설정: {report.SettingsSummary}");
            log.AppendLine("판정 기준: 정답(클리어 + 놓은 배치 오브젝트가 모두 실제로 상호작용)이 정확히 1개면 통과, 0개 또는 2개 이상이면 불통과.");
            log.AppendLine("          출발 방향이 다르면 다른 정답으로 센다. 일부 오브젝트만 써도 정답이다. 쓰이지 않은 오브젝트가 있는 배치는 정답에서 뺀다.");
            log.AppendLine();

            log.AppendLine("==== 요약 ====");
            foreach (ValidationResult result in report.Results)
            {
                if (result.Kind == ValidationJobKind.Map)
                {
                    log.AppendLine($"[{result.Verdict}] {result.SceneName} — 정답 {result.SolutionCount}개, 런 {result.RunCount}회, " +
                                   $"use case {Summarize(result.UseCases)}, {result.ElapsedSeconds:0}초");
                }
                else
                {
                    log.AppendLine($"[UI] {result.SceneName} — use case {Summarize(result.UseCases)}");
                }
                if (!string.IsNullOrEmpty(result.Error)) log.AppendLine($"    오류: {FirstLine(result.Error)}");
            }
            log.AppendLine();

            foreach (ValidationResult result in report.Results)
            {
                if (result.Kind == ValidationJobKind.Map) WriteMap(log, result);
                else WriteUi(log, result);
            }

            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(path, log.ToString(), new UTF8Encoding(true));
        }

        private static void WriteMap(StringBuilder log, ValidationResult result)
        {
            log.AppendLine($"==== 맵: {result.SceneName} ({result.ScenePath}) ====");
            log.AppendLine($"판정: {result.Verdict}{(string.IsNullOrEmpty(result.VerdictReason) ? string.Empty : " — " + result.VerdictReason)}");
            if (!string.IsNullOrEmpty(result.Error)) log.AppendLine($"오류: {result.Error}");
            if (!string.IsNullOrEmpty(result.SearchEngine))
            {
                log.AppendLine($"탐색: {result.SearchEngine}, {(result.SearchCompleted ? "모든 경우 완료" : "끝까지 하지 못함")}, 실행한 배치 경우 {result.SimRunCount}개, {result.SimSeconds:0.0}초");
                log.AppendLine($"물리 재검증: {result.CheckedCases.Count}개 (정답 {result.Solutions.Count}개 + 무작위 {result.RandomRequested}개 요청, 시드 {result.RandomSeed}), 불일치 {result.Mismatches.Count}개");
                log.AppendLine($"시뮬레이터가 실행한 모든 경우: {result.SimCasesPath}");
            }
            else
            {
                log.AppendLine($"탐색: Unity 물리, {(result.SearchCompleted ? "모든 경우 완료" : "끝까지 하지 못함")}, 실행한 배치 경우 {result.AllCases.Count}개");
                if (!string.IsNullOrEmpty(result.SimFallbackReason)) log.AppendLine($"시뮬레이터를 쓰지 않은 이유: {result.SimFallbackReason}");
            }
            log.AppendLine($"스폰 칸: {result.SpawnCell}");
            var inventory = new List<string>();
            foreach (InventoryRecord item in result.Inventory) inventory.Add($"{item.TileName} ×{item.Count}");
            log.AppendLine($"배치 오브젝트: {(inventory.Count > 0 ? string.Join(", ", inventory) : "없음")}");
            log.AppendLine();

            log.AppendLine($"정답 ({result.Solutions.Count}개):");
            if (result.Solutions.Count == 0) log.AppendLine("  없음");
            foreach (CaseRecord record in result.Solutions) log.AppendLine("  " + CaseLine(record, false));
            log.AppendLine();

            if (result.Mismatches.Count > 0)
            {
                log.AppendLine($"시뮬레이터 불일치 ({result.Mismatches.Count}개):");
                foreach (CaseRecord record in result.Mismatches) log.AppendLine("  " + CaseLine(record, true) + " | " + record.MismatchReason);
                log.AppendLine();
            }

            if (result.SimNotes.Count > 0)
            {
                log.AppendLine("시뮬레이터 참고:");
                foreach (string note in result.SimNotes) log.AppendLine("  " + note);
                log.AppendLine();
            }

            if (result.NearMisses.Count > 0)
            {
                log.AppendLine($"근접 실패 (별을 많이 모은 순, {result.NearMisses.Count}개):");
                foreach (CaseRecord record in result.NearMisses) log.AppendLine("  " + CaseLine(record, true));
                log.AppendLine();
            }

            WriteUseCases(log, result.UseCases);

            if (!string.IsNullOrEmpty(result.SearchEngine))
            {
                log.AppendLine($"물리 재검증한 경우 ({result.CheckedCases.Count}개)  * 표시는 쓰이지 않은(상호작용 없는) 배치 오브젝트");
                foreach (CaseRecord record in result.CheckedCases) log.AppendLine("  " + CaseLine(record, true));
                log.AppendLine($"시뮬레이터가 실행한 모든 경우 {result.SimRunCount}개는 {result.SimCasesPath} 에 있습니다.");
            }
            else
            {
                log.AppendLine($"실행한 모든 배치 경우 ({result.AllCases.Count}개)  * 표시는 쓰이지 않은(상호작용 없는) 배치 오브젝트");
                foreach (CaseRecord record in result.AllCases) log.AppendLine("  " + CaseLine(record, true));
            }
            log.AppendLine();
        }

        private static void WriteUi(StringBuilder log, ValidationResult result)
        {
            log.AppendLine($"==== UI use case: {result.SceneName} ({result.ScenePath}) ====");
            if (!string.IsNullOrEmpty(result.Error)) log.AppendLine($"오류: {result.Error}");
            WriteUseCases(log, result.UseCases);
        }

        private static void WriteUseCases(StringBuilder log, List<UseCaseResult> useCases)
        {
            if (useCases.Count == 0) return;
            log.AppendLine($"Use case 검사 ({Summarize(useCases)}):");
            foreach (UseCaseResult item in useCases)
            {
                string detail = string.IsNullOrEmpty(item.Detail) ? string.Empty : $" — {item.Detail}";
                log.AppendLine($"  [{item.Status}] {item.Group} / {item.UseCase} / {item.Check}{detail}");
            }
            log.AppendLine();
        }

        // 경우 한 줄: 번호, 출발 방향, 배치(위치), 결과
        public static string CaseLine(CaseRecord record, bool withResult)
        {
            var placements = new List<string>();
            foreach (PlacementRecord placement in record.Placements)
                placements.Add(placement + (withResult && !placement.Interacted ? "*" : string.Empty));
            string placementText = placements.Count > 0 ? string.Join(", ", placements) : "(배치 없음)";
            string kind = string.IsNullOrEmpty(record.CheckKind) ? string.Empty : $"[{record.CheckKind}] ";
            string line = $"{kind}#{record.Index} 출발 {record.Direction} | {placementText}";
            if (record.PhysicsChecked && !withResult) line += record.Mismatch ? " | 물리 불일치" : " | 물리 확인";
            if (!withResult) return line;
            line += $" | {record.Outcome} | 별 {record.Stars} | 이동 {record.CellsTravelled:0.0}칸";
            if (record.IsSolution) line += " | 정답";
            if (record.PhysicsChecked)
                line += $" | 물리: {record.PhysicsOutcome}, 별 {record.PhysicsStars}{(record.PhysicsIsSolution ? ", 정답" : string.Empty)} → {(record.Mismatch ? "불일치" : "일치")}";
            if (!string.IsNullOrEmpty(record.Note)) line += $" | {record.Note}";
            return line;
        }

        public static string Summarize(List<UseCaseResult> useCases)
        {
            int pass = 0, fail = 0, other = 0;
            foreach (UseCaseResult item in useCases)
            {
                if (item.Status == CheckStatus.Pass) pass++;
                else if (item.Status == CheckStatus.Fail) fail++;
                else other++;
            }
            return $"통과 {pass} / 불통과 {fail} / 기타 {other}";
        }

        private static string FirstLine(string text)
        {
            int index = text.IndexOf('\n');
            return index < 0 ? text : text.Substring(0, index);
        }
    }
}
#endif