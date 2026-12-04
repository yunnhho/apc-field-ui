using System.Globalization;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    /// <summary>판정 기준과 표시 형식(요구사항서 8·9·14절). 항목마다 판정 함수 하나를 상태·램프·카드·표가 같이 쓴다.</summary>
    internal static class Spec
    {
        public const double PressMin = 8.0, PressMax = 12.0;        // kN
        public const double DepthMin = 42.50, DepthMax = 42.80;     // mm
        public const double TorqueMin = 108.0, TorqueMax = 122.0;   // N·m (볼트별)
        public const int AngleMin = 25, AngleMax = 40;              // °
        public const double LeakMax = 0.50, LeakWarn = 0.40;        // cc/min
        public const double TestPressureMin = 9.8, TestPressureMax = 10.2;   // bar
        public const int RetestMax = 3;          // 확인 필요 → 메인 세션 답: 3회까지
        public const int HourlyTarget = 30;      // EA
        public const double HourlyWarnShare = 0.8;
        public const int BoxSize = 12;
        public const int LowRemain = 20;         // 잔량 20개 이하 경고
        public const int CalibrationDays = 30;
        public const string SupervisorPrefix = "EMP-8";

        private static readonly System.Text.RegularExpressions.Regex Badge = new System.Text.RegularExpressions.Regex(@"^EMP-\d{5}$");

        public static bool IsBadge(string code) { return Badge.IsMatch(code); }
        public static bool IsSupervisor(string code) { return IsBadge(code) && code.StartsWith(SupervisorPrefix); }

        public static StatusKind Press(double v) { return v < PressMin || v > PressMax ? StatusKind.Alarm : StatusKind.Run; }
        public static StatusKind Depth(double v) { return v < DepthMin || v > DepthMax ? StatusKind.Alarm : StatusKind.Run; }
        public static StatusKind Torque(double v) { return v < TorqueMin || v > TorqueMax ? StatusKind.Alarm : StatusKind.Run; }
        public static StatusKind Angle(int v) { return v < AngleMin || v > AngleMax ? StatusKind.Alarm : StatusKind.Run; }

        public static StatusKind Leak(double v)
        {
            if (v > LeakMax) return StatusKind.Alarm;
            return v >= LeakWarn ? StatusKind.Warn : StatusKind.Run;
        }

        public static bool PressureValid(double bar) { return bar >= TestPressureMin && bar <= TestPressureMax; }

        /// <summary>현재 시간대 실적이 목표의 80 % 미만이면 경고(목표 30 → 24 미만, 즉 23부터).</summary>
        public static StatusKind Hourly(int count)
        {
            return count < HourlyTarget * HourlyWarnShare ? StatusKind.Warn : StatusKind.Run;
        }

        public static StatusKind Remain(int remain)
        {
            if (remain <= 0) return StatusKind.Alarm;
            return remain <= LowRemain ? StatusKind.Warn : StatusKind.Run;
        }

        public static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Qty(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
    }
}
