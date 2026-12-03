using System;
using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>판정 결과(상태색 + 사유 한 줄 + 짧은 말).</summary>
    internal sealed class Verdict
    {
        public Verdict(StatusKind kind, string reason, string word) { Kind = kind; Reason = reason; Word = word; }
        public StatusKind Kind { get; }
        public string Reason { get; }
        public string Word { get; }
    }

    /// <summary>
    /// 판정 기준(요구사항서 7절)과 판정 함수. 상태 문구·램프·카드·타일·이력·QA dialog 모두 이 함수들만 쓴다.
    /// </summary>
    internal static class Judge
    {
        /// <summary>F0 기준 온도(℃).</summary>
        public const double RefTemp = 121.1;
        /// <summary>유지 단계 온도 편차 누적이 이 초 이상이면 자동 보류.</summary>
        public const int DeviationHoldSec = 60;
        /// <summary>냉각 단계 압력이 이 값 미만이면 알람(파우치 팽창 위험), kgf/cm².</summary>
        public const double MinCoolingPressure = 1.0;
        /// <summary>충전 완료 후 살균 시작까지 허용 분(이내 = 같으면 허용).</summary>
        public const int MaxWaitMinutes = 90;
        /// <summary>살균기 1대 최대 카트 수.</summary>
        public const int MaxCarts = 4;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>샘플 1초 구간의 F0 증분(분). T = 냉점 PV2.</summary>
        public static double F0Step(double tempPv2, double dtSec) { return Math.Pow(10, (tempPv2 - RefTemp) / 10) * dtSec / 60; }

        /// <summary>유지 단계 편차: 살균 온도 미만만(같으면 정상).</summary>
        public static bool IsDeviation(double tempPv1, double sterTemp) { return tempPv1 < sterTemp; }

        /// <summary>냉각 단계에서 압력 1.0 kgf/cm² 미만이면 알람.</summary>
        public static bool IsLowCoolingPressure(Stage stage, double pressure) { return stage == Stage.Cooling && !double.IsNaN(pressure) && pressure < MinCoolingPressure; }

        /// <summary>완료 판정. 이상 정지·편차 60초 이상·F0 &lt; 최소 → 보류, 최소 ≤ F0 &lt; 목표 → 주의(최소와 같으면 주의).</summary>
        public static BatchState FinalState(double f0, SterCondition c, int deviationSec, bool fault)
        {
            if (fault || deviationSec >= DeviationHoldSec || f0 < c.MinF0) return BatchState.Hold;
            return f0 < c.TargetF0 ? BatchState.Caution : BatchState.Normal;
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

        public static string F0Text(double f0) { return double.IsNaN(f0) ? "" : f0.ToString("0.0", Inv); }
        public static string TempText(double t) { return double.IsNaN(t) ? "" : t.ToString("0.0", Inv); }
        public static string PressureText(double p) { return double.IsNaN(p) ? "" : p.ToString("0.00", Inv); }
        public static string MinSec(int seconds) { return seconds < 0 ? "" : (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"); }

        /// <summary>완료 판정의 사유 문장(자동 보류 사유는 하나만, 이상 정지 &gt; 편차 &gt; F0 순).</summary>
        public static string FinalReason(double f0, SterCondition c, int deviationSec, bool fault)
        {
            switch (FinalState(f0, c, deviationSec, fault))
            {
                case BatchState.Hold:
                    if (fault) return "이상 정지";
                    if (deviationSec >= DeviationHoldSec) return "온도 편차 " + deviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)";
                    return "F0 " + F0Text(f0) + " 분 < 최소 " + F0Text(c.MinF0);
                case BatchState.Caution: return "F0 " + F0Text(f0) + " 분 (목표 " + F0Text(c.TargetF0) + ")";
                default: return "";
            }
        }

        public static string StateWord(BatchState s) { return s == BatchState.Hold ? "보류" : s == BatchState.Caution ? "주의" : "정상"; }

        public static StatusKind StateKind(BatchState s) { return s == BatchState.Hold ? StatusKind.Alarm : s == BatchState.Caution ? StatusKind.Warn : StatusKind.Run; }

        public static string JudgementWord(Judgement j)
        {
            switch (j)
            {
                case Judgement.Release: return "출고 가능";
                case Judgement.Hold: return "보류";
                case Judgement.Discard: return "폐기";
                default: return "미판정";
            }
        }

        /// <summary>살균기 한 대의 판정(타일·판정판·상세 카드가 모두 이것을 쓴다).</summary>
        public static Verdict Machine(MachineState m)
        {
            if (m.Stage == Stage.Idle) return new Verdict(StatusKind.Stop, "", "");
            if (m.Fault) return new Verdict(StatusKind.Alarm, "이상 정지", "이상 정지");
            if (IsLowCoolingPressure(m.Stage, m.Pressure))
                return new Verdict(StatusKind.Alarm, "냉각 압력 저하 " + PressureText(m.Pressure) + " kgf/cm² (하한 " + MinCoolingPressure.ToString("0.00", Inv) + ")", "냉각 압력 저하");
            if (m.DeviationSec >= DeviationHoldSec)
                return new Verdict(StatusKind.Alarm, "온도 편차 " + m.DeviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)", "자동 보류");
            if (m.Stage == Stage.Done)
            {
                var state = FinalState(m.F0, m.Condition, m.DeviationSec, m.Fault);
                string word = state == BatchState.Hold ? "자동 보류" : state == BatchState.Caution ? "F0 주의" : "";
                return new Verdict(StateKind(state), state == BatchState.Normal ? "" : StateWord(state) + " · " + FinalReason(m.F0, m.Condition, m.DeviationSec, m.Fault), word);
            }
            if (m.DeviationSec > 0) return new Verdict(StatusKind.Warn, "온도 편차 " + m.DeviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)", "온도 편차");
            return new Verdict(StatusKind.Run, "", "");
        }
    }
}
