using System.Globalization;
using APC.UI.Theming;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 판정 한 곳. 상태 문구·램프·카드·시간대 표가 모두 이 함수들을 쓴다.</summary>
    internal sealed class Verdict
    {
        public readonly string Text, Sub;
        public readonly StatusKind Status;
        public Verdict(string text, string sub, StatusKind status) { Text = text; Sub = sub; Status = status; }
    }

    internal static class PackJudge
    {
        // 요구사항서 6장·5장 값. 한도 0.5 % = 1000분의 5 (정수로 비교해 반올림 오차를 피한다).
        public const int DefectLimitPermille = 5;
        public const int NormalSpeed = 240;           // 블리스터/분
        public const int LowSpeedPercent = 80;        // 정상의 80 % 미만
        public const int LowSpeedMinutesLimit = 10;   // 10분 이상 이어지면 경고
        public const string QaBadgePrefix = "EMP-7";
        public const string WorkerBadgePrefix = "EMP-";
        public const string OrderPrefix = "WO-";

        public static readonly string[] TypeCodes = { "D01", "D02", "D03", "D04" };
        public static readonly string[] TypeNames = { "실링 불량", "포켓 빈칸", "인쇄 불량", "호일 찢김" };
        public const int VisionIndex = 1;   // D02는 비전 자동 — 작업자 입력 목록에서 뺀다

        /// <summary>한도 초과(같으면 정상).</summary>
        public static bool OverLimit(int defects, int punched)
        {
            return punched > 0 && defects * 1000L > punched * (long)DefectLimitPermille;
        }

        public static string RateText(int defects, int punched)
        {
            return punched <= 0 ? "" : (100.0 * defects / punched).ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static bool LowSpeed(MachineState m)
        {
            return m.Running && m.SpeedPerMin * 100 < NormalSpeed * LowSpeedPercent && m.LowSpeedMinutes >= LowSpeedMinutesLimit;
        }

        public static string Count(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }

        /// <summary>화면 전체를 대표하는 한 가지 판정(우선순위: 대기 → 정지 → 불량률 → 속도 → 정상).</summary>
        public static Verdict Evaluate(bool hasJob, MachineState m, int defects)
        {
            if (!hasJob) return new Verdict("작업 대기", "작업 지시 바코드를 스캔하세요", StatusKind.Stop);
            if (!m.Running) return new Verdict("정지", "포장기 정지 · 실적 마감 가능", StatusKind.Stop);
            if (OverLimit(defects, m.Punched))
                return new Verdict("불량률 초과", RateText(defects, m.Punched) + " % (한도 0.5) · 마감 시 QA 승인 필요", StatusKind.Warn);
            if (LowSpeed(m))
                return new Verdict("속도 저하", m.SpeedPerMin + " 블리스터/분 · 정상의 80 % 미만 " + m.LowSpeedMinutes + "분째", StatusKind.Warn);
            return new Verdict("운전 중", "정상 운전 · " + m.SpeedPerMin + " 블리스터/분", StatusKind.Run);
        }

        /// <summary>시간대 한 줄의 상태 문구(최악 하나, 같으면 앞의 것).</summary>
        public static Verdict EvaluateHour(HourRow h)
        {
            if (OverLimit(h.DefectTotal, h.Punched)) return new Verdict("불량률 초과", "", StatusKind.Warn);
            if (h.PocketEmpty > 0) return new Verdict("포켓 빈칸 " + h.PocketEmpty + "건", "", StatusKind.Warn);
            return new Verdict("정상", "", StatusKind.Run);
        }
    }
}
