using System;
using System.Globalization;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    /// <summary>판정 함수와 표시 형식. 항목마다 판정 함수 하나를 상태 글·램프·표 모두가 쓴다. 원값으로 비교하고 표시할 때만 반올림.</summary>
    internal static class Judges
    {
        // 요구사항서 8·9·14절 기준값
        public const double ForceMin = 8.0, ForceMax = 12.0;
        public const double DepthMin = 42.50, DepthMax = 42.80;
        public const double TorqueMin = 108.0, TorqueMax = 122.0;
        public const int AngleMin = 25, AngleMax = 40;
        public const double LeakMax = 0.50, LeakWarnFrom = 0.40;
        public const double TestPressureMin = 9.8, TestPressureMax = 10.2;
        public const int LowRemaining = 20;            // 잔량 이하 경고, 0이면 조립 막음
        public const int HourlyTarget = 30;
        public const double HourlyWarnShare = 0.8;     // 목표의 80 % 미만이면 경고
        public const int BoxCapacity = 12;
        public const int MaxRetests = 3;               // 같은 시리얼 누설 재시험 최대 3회(첫 시험 제외) — 4회째 스캔은 거부
        public const int CalibrationValidDays = 30;
        public const string SupervisorPrefix = "EMP-8";
        public const string BadgePrefix = "EMP-";

        public static bool InRange(double v, double min, double max) { return v >= min && v <= max; }

        public static bool ForceOk(double v) { return InRange(v, ForceMin, ForceMax); }
        public static bool DepthOk(double v) { return InRange(v, DepthMin, DepthMax); }
        public static bool TorqueOk(double v) { return InRange(v, TorqueMin, TorqueMax); }
        public static bool AngleOk(int v) { return v >= AngleMin && v <= AngleMax; }

        public static bool PressureValid(double bar) { return InRange(bar, TestPressureMin, TestPressureMax); }

        /// <summary>누설량 판정: NG(초과) / Warn(0.40 이상 OK) / Run. 시험 압력이 벗어나면 판정 없음(Stop).</summary>
        public static StatusKind Leak(double leak, double bar)
        {
            if (!PressureValid(bar)) return StatusKind.Stop;
            if (leak > LeakMax) return StatusKind.Alarm;
            return leak >= LeakWarnFrom ? StatusKind.Warn : StatusKind.Run;
        }

        public static string LeakWord(double leak, double bar)
        {
            switch (Leak(leak, bar))
            {
                case StatusKind.Stop: return "시험 무효";
                case StatusKind.Alarm: return "NG";
                case StatusKind.Warn: return "OK · 경고";
                default: return "OK";
            }
        }

        /// <summary>LOT 잔량 상태: 0 소진(Alarm, 조립 막음), 20 이하 경고.</summary>
        public static StatusKind Remaining(int remaining)
        {
            if (remaining <= 0) return StatusKind.Alarm;
            return remaining <= LowRemaining ? StatusKind.Warn : StatusKind.Run;
        }

        public static string RemainingWord(int remaining)
        {
            switch (Remaining(remaining))
            {
                case StatusKind.Alarm: return "소진";
                case StatusKind.Warn: return "경고";
                default: return "정상";
            }
        }

        /// <summary>현재 시간대 실적이 목표의 80 % 미만이면 경고(작업은 막지 않음).</summary>
        public static bool HourlyLow(int thisHour) { return thisHour < HourlyTarget * HourlyWarnShare; }

        public static bool IsSupervisor(string badge) { return badge != null && badge.StartsWith(SupervisorPrefix, StringComparison.Ordinal); }
        public static bool IsBadge(string code) { return code != null && code.StartsWith(BadgePrefix, StringComparison.Ordinal); }

        /// <summary>사원증 형식 EMP- + 5자리 숫자.</summary>
        public static bool ValidBadge(string code)
        {
            if (!IsBadge(code) || code.Length != BadgePrefix.Length + 5) return false;
            for (int i = BadgePrefix.Length; i < code.Length; i++) if (code[i] < '0' || code[i] > '9') return false;
            return true;
        }

        /// <summary>체결 공구 교정일이 30일 이내면 유효.</summary>
        public static bool CalibrationValid(DateTime calibrated, DateTime today) { return (today.Date - calibrated.Date).TotalDays <= CalibrationValidDays; }

        // 표시 형식 (요구사항서 14절)
        public static string Qty(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Kn(double v) { return Num(v, "0.0"); }
        public static string Mm(double v) { return Num(v, "0.00"); }
        public static string Nm(double v) { return Num(v, "0.0"); }
        public static string Cc(double v) { return Num(v, "0.00"); }
        public static string Bar(double v) { return Num(v, "0.0"); }
        public static string Pct(double v) { return Num(v, "0.0"); }
        public static string Deg(int v) { return v.ToString(CultureInfo.InvariantCulture); }
        public static string Date(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string Time(DateTime d) { return d.ToString("HH:mm:ss", CultureInfo.InvariantCulture); }
        public static string DateTimeText(DateTime d) { return d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        private static string Num(double v, string format)
        {
            return double.IsNaN(v) ? "" : v.ToString(format, CultureInfo.InvariantCulture);
        }

        public static string Angle(int v) { return v < 0 ? "" : Deg(v); }

        /// <summary>조립 결과 한 줄의 NG 이유. 모두 범위 안이면 null (경계값은 OK). 해당 공정이 아닌 값(NaN, -1)은 보지 않는다.</summary>
        public static string AssemblyReason(AssemblyRow r)
        {
            string why = Out("압입력", "kN", r.Force, ForceMin, ForceMax, Kn);
            why = why ?? Out("압입 깊이", "mm", r.Depth, DepthMin, DepthMax, Mm);
            why = why ?? Out("볼트1 토크", "N·m", r.Torque1, TorqueMin, TorqueMax, Nm);
            why = why ?? OutAngle("볼트1 각도", r.Angle1);
            why = why ?? Out("볼트2 토크", "N·m", r.Torque2, TorqueMin, TorqueMax, Nm);
            return why ?? OutAngle("볼트2 각도", r.Angle2);
        }

        private static string Out(string name, string unit, double v, double min, double max, Func<double, string> fmt)
        {
            if (double.IsNaN(v)) return null;
            if (v > max) return name + " " + fmt(v) + " " + unit + " (상한 " + fmt(max) + ")";
            if (v < min) return name + " " + fmt(v) + " " + unit + " (하한 " + fmt(min) + ")";
            return null;
        }

        private static string OutAngle(string name, int v)
        {
            if (v < 0) return null;
            if (v > AngleMax) return name + " " + Deg(v) + " ° (상한 " + AngleMax + ")";
            if (v < AngleMin) return name + " " + Deg(v) + " ° (하한 " + AngleMin + ")";
            return null;
        }
    }
}
