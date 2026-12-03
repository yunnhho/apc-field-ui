using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>판정 결과: 색(Status)과 화면 글.</summary>
    internal sealed class Verdict
    {
        public Verdict(StatusKind status, string word, string reason)
        {
            Status = status;
            Word = word;
            Reason = reason;
        }

        public StatusKind Status { get; private set; }
        /// <summary>정상 / 주의 / 보류 같은 판정 단어.</summary>
        public string Word { get; private set; }
        /// <summary>사유 한 줄. 사유가 없으면 "".</summary>
        public string Reason { get; private set; }
    }

    /// <summary>
    /// 정한 기준값과 판정 함수. 측정 항목마다 판정 함수 하나를 화면 전체(타일·카드·판정판·표·dialog)가 같이 쓴다.
    /// 경계: 살균 온도와 같은 온도는 정상(미만이면 편차), F0가 최소 F0와 같으면 주의, 편차 누적 60초 이상이면 보류.
    /// </summary>
    internal static class RetortRules
    {
        public const int MaxCarts = 4;
        public const int FillToStartLimitMinutes = 90;
        public const int DeviationHoldSeconds = 60;
        public const double CoolingPressureMin = 1.0;

        public static string StageWord(RetortStage stage)
        {
            switch (stage)
            {
                case RetortStage.Heating: return "승온";
                case RetortStage.Holding: return "유지";
                case RetortStage.Cooling: return "냉각";
                case RetortStage.Done: return "완료";
                default: return "대기";
            }
        }

        public static bool IsBusy(RetortStage stage)
        {
            return stage == RetortStage.Heating || stage == RetortStage.Holding || stage == RetortStage.Cooling;
        }

        /// <summary>유지 중 온도 PV 1이 살균 온도 미만이면 편차 중. 같으면 정상.</summary>
        public static bool IsDeviating(RetortState r, SterCondition c)
        {
            return r.Stage == RetortStage.Holding && r.Pv1 < c.Temp;
        }

        public static bool IsPressureLow(RetortState r)
        {
            return r.Stage == RetortStage.Cooling && r.Pressure < CoolingPressureMin;
        }

        /// <summary>완료 시 F0 판정: 최소 미만 보류, 최소 이상 목표 미만 주의, 목표 이상 정상.</summary>
        public static Verdict JudgeF0(double f0, SterCondition c)
        {
            if (f0 < c.MinF0) return new Verdict(StatusKind.Alarm, "보류", "F0 " + f0.ToString("0.0") + " 분 (최소 " + c.MinF0.ToString("0.0") + ")");
            if (f0 < c.TargetF0) return new Verdict(StatusKind.Warn, "주의", "F0 " + f0.ToString("0.0") + " 분 (목표 " + c.TargetF0.ToString("0.0") + ")");
            return new Verdict(StatusKind.Run, "정상", "");
        }

        /// <summary>진행 중·완료 살균기 한 대의 판정. 타일 색, 판정판, 카드가 모두 이 결과를 쓴다.</summary>
        public static Verdict JudgeRetort(RetortState r, SterCondition c)
        {
            if (r.Stage == RetortStage.Idle) return new Verdict(StatusKind.Stop, "대기", "");
            if (r.Fault) return new Verdict(StatusKind.Alarm, "보류", "이상 정지 (M100)");
            if (r.DeviationSec >= DeviationHoldSeconds)
                return new Verdict(StatusKind.Alarm, "보류", "온도 편차 누적 " + r.DeviationSec + "초 (기준 " + DeviationHoldSeconds + ")");
            if (IsDeviating(r, c))
                return new Verdict(StatusKind.Alarm, "온도 편차", "온도 PV 1 " + r.Pv1.ToString("0.0") + " ℃ (살균 온도 " + c.Temp.ToString("0.0") + ") · 누적 " + r.DeviationSec + "초");
            if (IsPressureLow(r))
                return new Verdict(StatusKind.Alarm, "압력 저하", "냉각 압력 " + r.Pressure.ToString("0.00") + " kgf/cm² (하한 " + CoolingPressureMin.ToString("0.00") + ")");
            if (r.Stage == RetortStage.Done)
            {
                Verdict f0 = JudgeF0(r.F0, c);
                return f0.Status == StatusKind.Run ? new Verdict(StatusKind.Run, "정상", "") : f0;
            }
            if (r.DeviationSec > 0) return new Verdict(StatusKind.Warn, "온도 편차", "온도 편차 누적 " + r.DeviationSec + "초 (기준 " + DeviationHoldSeconds + ")");
            return new Verdict(StatusKind.Run, "정상", "");
        }

        /// <summary>완료 배치 기록의 판정(조회 화면 상태 열·QA dialog).</summary>
        public static Verdict JudgeBatch(BatchRecord b, SterCondition c)
        {
            if (b.Fault) return new Verdict(StatusKind.Alarm, "보류", "이상 정지");
            if (b.DeviationSec >= DeviationHoldSeconds)
                return new Verdict(StatusKind.Alarm, "보류", "온도 편차 누적 " + b.DeviationSec + "초 (기준 " + DeviationHoldSeconds + ")");
            return JudgeF0(b.FinalF0, c);
        }

        /// <summary>mm:ss</summary>
        public static string Mmss(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }
    }
}
