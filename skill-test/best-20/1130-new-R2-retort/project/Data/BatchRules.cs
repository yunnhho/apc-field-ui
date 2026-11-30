using System;
using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>한 살균기의 판정 한 건: 상태 색, 짧은 이름, 사유 한 줄(정상이면 Reason = "").</summary>
    internal sealed class RetortVerdict
    {
        public readonly StatusKind Status;
        public readonly string Title;
        public readonly string Reason;

        public RetortVerdict(StatusKind status, string title, string reason)
        {
            Status = status; Title = title; Reason = reason;
        }
    }

    /// <summary>
    /// 요구사항서 3·7절의 규칙과 표시 형식. 타일·판정판·카드·조회 표·QA dialog가 모두 여기 함수 하나씩만 쓴다.
    /// F0는 원값으로 비교한다(화면에 6.0으로 보여도 원값이 최소 미만이면 보류). 온도·압력은 표시 소수로 반올림해 비교한다.
    /// </summary>
    internal static class BatchRules
    {
        public const int MaxCartsPerBatch = 4;
        public const int FillToStartLimitMinutes = 90;     // 충전 완료 후 이 시간 "이내"에 시작(같으면 통과)
        public const int DeviationHoldSec = 60;            // 온도 편차 누적 이 값 이상 → 자동 보류
        public const double CoolPressureMin = 1.0;         // 냉각 단계 압력 이 값 미만 → 알람(같으면 정상)
        public const double F0ReferenceTemp = 121.1;       // F0 공식 기준 온도

        public static double Round1(double v) { return Math.Round(v, 1, MidpointRounding.AwayFromZero); }
        public static double Round2(double v) { return Math.Round(v, 2, MidpointRounding.AwayFromZero); }

        /// <summary>유지 단계 기준 온도계(PV 1)가 살균 온도 미만인가(같으면 정상).</summary>
        public static bool IsBelowSetpoint(double refTemp, double setpoint) { return Round1(refTemp) < Round1(setpoint); }

        public static bool IsLowCoolPressure(double pressure) { return Round2(pressure) < CoolPressureMin; }

        /// <summary>최종 F0 판정: 최소 미만 보류, 최소 이상 목표 미만 주의(최소와 같으면 주의), 목표 이상 정상.</summary>
        public static BatchState FinalState(double f0, SterCondition c)
        {
            if (f0 < c.MinF0) return BatchState.Hold;   // 원값 비교(HACCP: 안전 쪽). 표시만 0.1로 반올림
            return f0 < c.TargetF0 ? BatchState.Caution : BatchState.Normal;
        }

        /// <summary>끝난 배치의 자동 판정 사유. 정상이면 "".</summary>
        public static string StateReason(BatchState state, double f0, int deviationSec, bool emergencyStop, SterCondition c)
        {
            if (emergencyStop) return "이상 정지 · 배치 즉시 보류";
            if (deviationSec >= DeviationHoldSec) return "온도 편차 누적 " + deviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)";
            if (state == BatchState.Hold) return "F0 미달 " + F0Detail(f0) + " 분 (최소 " + F0(c.MinF0) + ")";
            if (state == BatchState.Caution) return "F0 주의 " + F0Detail(f0) + " 분 (목표 " + F0(c.TargetF0) + ")";
            return "";
        }

        public static BatchState FinalState(double f0, int deviationSec, bool emergencyStop, SterCondition c)
        {
            if (emergencyStop || deviationSec >= DeviationHoldSec) return BatchState.Hold;
            return FinalState(f0, c);
        }

        /// <summary>살균기 한 대의 지금 판정(타일 색·판정판·카드가 같이 쓴다).</summary>
        public static RetortVerdict Judge(RetortStatus s, SterCondition c)
        {
            if (s.Stage == RetortStage.Standby && !s.EmergencyStop) return new RetortVerdict(StatusKind.Stop, "대기", "");
            if (s.EmergencyStop) return new RetortVerdict(StatusKind.Alarm, "이상 정지", StateReason(BatchState.Hold, s.F0, s.DeviationSec, true, c));
            if (s.DeviationSec >= DeviationHoldSec) return new RetortVerdict(StatusKind.Alarm, "보류", StateReason(BatchState.Hold, s.F0, s.DeviationSec, false, c));
            if (s.Stage == RetortStage.Cool && s.Pressure.HasValue && IsLowCoolPressure(s.Pressure.Value))
                return new RetortVerdict(StatusKind.Alarm, "압력 미달", "냉각 압력 미달 " + Pressure(s.Pressure.Value) + " kgf/cm² (하한 " + Pressure(CoolPressureMin) + ")");
            if (s.Stage == RetortStage.Done)
            {
                BatchState st = FinalState(s.F0, c);
                if (st == BatchState.Hold) return new RetortVerdict(StatusKind.Alarm, "보류", StateReason(st, s.F0, s.DeviationSec, false, c));
                if (st == BatchState.Caution) return new RetortVerdict(StatusKind.Warn, "주의", StateReason(st, s.F0, s.DeviationSec, false, c));
                return new RetortVerdict(StatusKind.Run, "정상", "");
            }
            if (s.Stage == RetortStage.Hold && s.RefTemp.HasValue && IsBelowSetpoint(s.RefTemp.Value, c.Temperature))
                return new RetortVerdict(StatusKind.Warn, "온도 편차", "기준 온도계 " + Temp(s.RefTemp.Value) + " ℃ (살균 온도 " + Temp(c.Temperature) + ")");
            if (s.DeviationSec > 0)
                return new RetortVerdict(StatusKind.Warn, "온도 편차", "온도 편차 누적 " + s.DeviationSec + "초 (보류 기준 " + DeviationHoldSec + "초)");
            return new RetortVerdict(StatusKind.Run, "정상", "");
        }

        // ---- 표시 형식(요구사항서 10절) ----
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Temp(double v) { return v.ToString("0.0", Inv); }
        public static string Pressure(double v) { return v.ToString("0.00", Inv); }
        public static string F0(double v) { return v.ToString("0.0", Inv); }
        /// <summary>판정 사유용 F0: 원값이 한도 바로 옆이어도 알 수 있게 둘째 자리까지.</summary>
        public static string F0Detail(double v) { return v.ToString("0.00", Inv); }
        public static string Count(int v) { return v.ToString("#,0", Inv); }
        public static string Mmss(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }
        public static string DateTimeText(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm", Inv); }
        public static string TimeText(DateTime t) { return t.ToString("HH:mm:ss", Inv); }

        public static string StageText(RetortStage s)
        {
            switch (s)
            {
                case RetortStage.Heat: return "승온";
                case RetortStage.Hold: return "유지";
                case RetortStage.Cool: return "냉각";
                case RetortStage.Done: return "완료";
                default: return "대기";
            }
        }

        public static string StateText(BatchState s) { return s == BatchState.Hold ? "보류" : s == BatchState.Caution ? "주의" : "정상"; }

        public static StatusKind StateKind(BatchState s) { return s == BatchState.Hold ? StatusKind.Alarm : s == BatchState.Caution ? StatusKind.Warn : StatusKind.Run; }

        public static string VerdictText(QaVerdict v)
        {
            switch (v)
            {
                case QaVerdict.Release: return "출고 가능";
                case QaVerdict.Hold: return "보류";
                case QaVerdict.Discard: return "폐기";
                default: return "미판정";
            }
        }
    }
}
