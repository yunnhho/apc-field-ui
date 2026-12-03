using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 판정 기준 한 곳. 실시간(RetortJudge)·완료 배치(BatchJudge)·알람 이력·QA dialog가 모두 이 함수를 쓴다.
    /// 경계: 살균 온도와 같으면 정상, 압력 1.0 같으면 정상, F0가 최소 F0와 같으면 주의(보류 아님).
    /// </summary>
    internal static class Limits
    {
        public const int AutoHoldDeviationSec = 60;          // 편차 누적 이 값 이상이면 자동 보류
        public const double CoolingPressureMin = 1.0;        // kgf/cm², 냉각 단계 이 값 미만이면 알람
        public const int CartsMax = 4;
        public const int FillToStartMinutes = 90;            // 충전 완료 후 이 시간 이내 시작

        public static string Temp(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Pressure(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string F0(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Mmss(int seconds) { return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"); }
    }

    internal sealed class RetortVerdict
    {
        public RetortVerdict(StatusKind kind, string reason) { Kind = kind; Reason = reason; }
        public readonly StatusKind Kind;
        public readonly string Reason;   // 사유 문장(정상·대기면 "")
    }

    internal static class RetortJudge
    {
        public static RetortVerdict Evaluate(RetortState r)
        {
            if (r.Stage == Stage.Idle) return new RetortVerdict(StatusKind.Stop, "");
            if (r.FaultStop) return new RetortVerdict(StatusKind.Alarm, "이상 정지 · 즉시 보류");
            if (r.Stage == Stage.Cooling && r.Pressure < Limits.CoolingPressureMin)
                return new RetortVerdict(StatusKind.Alarm, "냉각 압력 저하 " + Limits.Pressure(r.Pressure) + " kgf/cm² (하한 " + Limits.Pressure(Limits.CoolingPressureMin) + ") · 파우치 팽창 위험");
            if (r.DeviationSec >= Limits.AutoHoldDeviationSec)
                return new RetortVerdict(StatusKind.Alarm, "온도 편차 누적 " + r.DeviationSec + "초 · 자동 보류");
            if (r.DeviationSec > 0)
                return new RetortVerdict(StatusKind.Warn, "온도 편차 누적 " + r.DeviationSec + "초 (" + Limits.AutoHoldDeviationSec + "초에서 자동 보류)");
            if (r.Stage == Stage.Done && r.Condition != null)
            {
                if (r.F0 < r.Condition.MinF0) return new RetortVerdict(StatusKind.Alarm, "F0 " + Limits.F0(r.F0) + " 분 (최소 " + Limits.F0(r.Condition.MinF0) + ") · 자동 보류");
                if (r.F0 < r.Condition.TargetF0) return new RetortVerdict(StatusKind.Warn, "F0 " + Limits.F0(r.F0) + " 분 (목표 " + Limits.F0(r.Condition.TargetF0) + ") · QA 판단");
            }
            return new RetortVerdict(StatusKind.Run, "");
        }

        public static string StageWord(Stage s)
        {
            switch (s)
            {
                case Stage.Heating: return "승온";
                case Stage.Hold: return "유지";
                case Stage.Cooling: return "냉각";
                case Stage.Done: return "완료";
                default: return "대기";
            }
        }
    }

    internal static class BatchJudge
    {
        public static BatchVerdict Final(BatchRecord b)
        {
            bool faulted = false;
            foreach (var e in b.Events) if (e.Item == "이상 정지") faulted = true;
            if (faulted) return new BatchVerdict(StatusKind.Alarm, "보류", "이상 정지 · 즉시 보류");
            if (b.DeviationSec >= Limits.AutoHoldDeviationSec)
                return new BatchVerdict(StatusKind.Alarm, "보류", "온도 편차 누적 " + b.DeviationSec + "초 (" + Limits.AutoHoldDeviationSec + "초 이상)");
            if (b.F0 < b.Condition.MinF0)
                return new BatchVerdict(StatusKind.Alarm, "보류", "F0 " + Limits.F0(b.F0) + " 분 (최소 " + Limits.F0(b.Condition.MinF0) + ")");
            if (b.F0 < b.Condition.TargetF0)
                return new BatchVerdict(StatusKind.Warn, "주의", "F0 " + Limits.F0(b.F0) + " 분 (목표 " + Limits.F0(b.Condition.TargetF0) + ")");
            return new BatchVerdict(StatusKind.Run, "정상", "");
        }
    }
}
