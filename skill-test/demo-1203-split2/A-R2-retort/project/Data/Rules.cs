using System.Globalization;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>판정 기준과 항목별 판정 함수(요구사항서 7절). 상태 문구·램프·카드·표·dialog가 모두 이 함수를 쓴다.</summary>
    internal static class Rules
    {
        public const double MinCoolPressure = 1.0;       // kgf/cm², 냉각 단계 미만이면 알람(같으면 정상)
        public const int DeviationHoldSeconds = 60;      // 편차 누적 이 값 이상이면 자동 보류
        public const int FillToStartMinutes = 90;        // 충전 완료 후 살균 시작 제한
        public const int MaxCarts = 4;
        public const string CartPrefix = "CT-";
        public const string BadgePrefix = "EMP-";

        public const string Normal = "정상", Caution = "주의", Hold = "보류";

        // PLC 단계 → 화면 단어
        public static string StageWord(SterStage s)
        {
            switch (s)
            {
                case SterStage.Heat: return "승온";
                case SterStage.Hold: return "유지";
                case SterStage.Cool: return "냉각";
                case SterStage.Done: return "완료";
                default: return "대기";
            }
        }

        /// <summary>냉각 압력 판정. 값 없음(NaN) = Stop.</summary>
        public static StatusKind PressureStatus(double pressure, SterStage stage)
        {
            if (double.IsNaN(pressure)) return StatusKind.Stop;
            return stage == SterStage.Cool && pressure < MinCoolPressure ? StatusKind.Alarm : StatusKind.Run;
        }

        /// <summary>온도 편차 누적 판정: 60초 이상 Alarm(자동 보류), 0 초과 Warn.</summary>
        public static StatusKind DeviationStatus(int seconds)
        {
            if (seconds >= DeviationHoldSeconds) return StatusKind.Alarm;
            return seconds > 0 ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>유지 중 PV1이 살균 온도 미만이면 편차(같으면 정상).</summary>
        public static bool IsDeviating(double pv1, double sterTemp) { return pv1 < sterTemp; }

        /// <summary>완료 F0 판정: 최소 미만 Alarm(보류), 최소 이상 목표 미만 Warn(주의), 목표 이상 Run.</summary>
        public static StatusKind F0Status(double f0, double minF0, double targetF0)
        {
            if (f0 < minF0) return StatusKind.Alarm;
            return f0 < targetF0 ? StatusKind.Warn : StatusKind.Run;
        }

        /// <summary>배치 상태 단어: 이상 정지·편차 60초 이상·F0 최소 미만 = 보류(자동), 주의, 정상.</summary>
        public static StatusKind BatchStatus(BatchRecord b, SterCondition c, out string word)
        {
            StatusKind f = F0Status(b.F0, c.MinF0, c.TargetF0);
            bool autoHold = b.Stopped || b.DeviationSec >= DeviationHoldSeconds || f == StatusKind.Alarm;
            if (autoHold) { word = Hold; return StatusKind.Alarm; }
            word = f == StatusKind.Warn ? Caution : Normal;
            return f;
        }

        // ---- 표시 형식(요구사항서 10절) ----
        public static string Temp(double v) { return double.IsNaN(v) ? "" : v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Pressure(double v) { return double.IsNaN(v) ? "" : v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string F0(double v) { return double.IsNaN(v) ? "" : v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Qty(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string MmSs(int seconds) { return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"); }
    }
}
