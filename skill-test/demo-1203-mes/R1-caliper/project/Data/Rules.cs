using System;
using System.Globalization;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    internal enum LeakVerdict { Ok, Caution, Ng, Invalid }

    /// <summary>판정 기준과 표시 형식. 측정 항목마다 판정 함수 하나, 화면·표·카드가 모두 이것을 쓴다(null = OK).</summary>
    internal static class Rules
    {
        public const double ForceMin = 8.0, ForceMax = 12.0;          // kN
        public const double DepthMin = 42.50, DepthMax = 42.80;       // mm
        public const double TorqueMin = 108.0, TorqueMax = 122.0;     // N·m (볼트별)
        public const int AngleMin = 25, AngleMax = 40;                // °
        public const double LeakMax = 0.50, LeakCaution = 0.40;       // cc/min
        public const double PressureMin = 9.8, PressureMax = 10.2;    // bar
        public const int StockWarn = 20;                              // 잔량 이하 경고
        public const int HourlyTarget = 30;                           // EA/시간
        public const double HourlyWarnShare = 0.80;                   // 목표의 80 % 미만 경고
        public const int BoxSize = 12;
        public const int CalibrationDays = 30;
        public const string SupervisorPrefix = "EMP-8";               // 반장 사원증
        public const string BadgePrefix = "EMP-";
        public const string SerialPrefix = "CP2-";
        public const string BoxPrefix = "BX-";

        public static string ForceReason(double v)
        {
            if (v > ForceMax) return "압입력 " + F1(v) + " kN (상한 " + F1(ForceMax) + ") 초과";
            if (v < ForceMin) return "압입력 " + F1(v) + " kN (하한 " + F1(ForceMin) + ") 미만";
            return null;
        }

        public static string DepthReason(double v)
        {
            if (v > DepthMax) return "압입 깊이 " + F2(v) + " mm (상한 " + F2(DepthMax) + ") 초과";
            if (v < DepthMin) return "압입 깊이 " + F2(v) + " mm (하한 " + F2(DepthMin) + ") 미만";
            return null;
        }

        public static string TorqueReason(double v, int bolt)
        {
            if (v > TorqueMax) return "볼트 " + bolt + " 토크 " + F1(v) + " N·m (상한 " + F1(TorqueMax) + ") 초과";
            if (v < TorqueMin) return "볼트 " + bolt + " 토크 " + F1(v) + " N·m (하한 " + F1(TorqueMin) + ") 미만";
            return null;
        }

        public static string AngleReason(int v, int bolt)
        {
            if (v > AngleMax) return "볼트 " + bolt + " 각도 " + v + " ° (상한 " + AngleMax + ") 초과";
            if (v < AngleMin) return "볼트 " + bolt + " 각도 " + v + " ° (하한 " + AngleMin + ") 미만";
            return null;
        }

        /// <summary>OP10 판정 이유(없으면 null).</summary>
        public static string Op10Reason(AssemblyRecord r) { return ForceReason(r.Force) ?? DepthReason(r.Depth); }

        /// <summary>OP20 판정 이유(없으면 null). 볼트 순서대로 첫 이유.</summary>
        public static string Op20Reason(AssemblyRecord r)
        {
            return TorqueReason(r.Torque1, 1) ?? AngleReason(r.Angle1, 1) ?? TorqueReason(r.Torque2, 2) ?? AngleReason(r.Angle2, 2);
        }

        public static LeakVerdict Leak(double leak, double pressure)
        {
            if (pressure < PressureMin || pressure > PressureMax) return LeakVerdict.Invalid;
            if (leak > LeakMax) return LeakVerdict.Ng;
            return leak >= LeakCaution ? LeakVerdict.Caution : LeakVerdict.Ok;
        }

        /// <summary>자재 잔량 상태: 0 이하 소진(조립 막음), 경고 이하 경고.</summary>
        public static StatusKind Stock(string lot, int remaining)
        {
            if (lot.Length == 0) return StatusKind.Stop;
            if (remaining <= 0) return StatusKind.Alarm;
            return remaining <= StockWarn ? StatusKind.Warn : StatusKind.Run;
        }

        public static bool HourlyLow(int done) { return done < HourlyTarget * HourlyWarnShare; }

        /// <summary>작업지시 마감을 막는 이유(없으면 null).</summary>
        public static string CloseBlock(string openBox, int openDefects)
        {
            string box = openBox.Length > 0 ? "열린 박스 " + openBox : null;
            string def = openDefects > 0 ? "미처리 불량 " + openDefects + "건" : null;
            if (box != null && def != null) return box + " · " + def;
            return box ?? def;
        }

        /// <summary>박스 마감을 막는 이유(없으면 null). 12개가 차면 가능, 작업지시 마지막 박스는 12개 미만도 가능.</summary>
        public static string BoxCloseBlock(int count, bool lastBox)
        {
            if (count >= BoxSize || (lastBox && count > 0)) return null;
            return count + " / " + BoxSize + " · " + (BoxSize - count) + "개 더 필요";
        }

        /// <summary>사원증 형식: EMP- + 5자리.</summary>
        public static bool IsBadge(string code)
        {
            int n;
            return code != null && code.Length == BadgePrefix.Length + 5 && code.StartsWith(BadgePrefix, StringComparison.Ordinal)
                && int.TryParse(code.Substring(BadgePrefix.Length), out n);
        }

        public static bool IsSupervisor(string badge) { return badge != null && badge.StartsWith(SupervisorPrefix, StringComparison.Ordinal); }

        public static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string F2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Count(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Time(DateTime t) { return t.ToString("HH:mm:ss", CultureInfo.InvariantCulture); }
        public static string Date(DateTime t) { return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string Pct(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
