using System;
using System.Collections.Generic;
using System.Globalization;
using APC.UI.Theming;

namespace CrimpCellOps.Data
{
    /// <summary>공정 기준과 판정 함수. 화면·표·dialog가 모두 여기를 쓴다(판정은 항목마다 한 곳).</summary>
    internal static class CrimpRules
    {
        public const decimal HeightNominal = 1.200m;       // 압착 높이 기준(mm)
        public const decimal HeightTolerance = 0.030m;     // ± 허용(경계 포함 OK)
        public const int NgStreakLimit = 3;                // 연속 NG 경고 횟수
        public const int ApplicatorLife = 500000;          // 어플리케이터 수명(타)
        public const int ApplicatorWarnPercent = 90;       // 이 % 이상이면 경고
        public const decimal DefectRateLimitPercent = 0.3m; // 불량률 한도(같으면 정상)

        public const string OrderPrefix = "WO-";
        public const string WirePrefix = "WR-";
        public const string TerminalPrefix = "TR-";
        public const string ApplicatorPrefix = "AP-";
        public const string BadgePrefix = "EMP-";
        public const string ForemanPrefix = "EMP-9";
        private const int ReelSerialLength = 5;            // "-nnnn"

        public static bool IsHeightOk(decimal height)
        {
            return Math.Abs(height - HeightNominal) <= HeightTolerance;
        }

        /// <summary>가장 최근 측정부터 거꾸로 연속 NG 횟수.</summary>
        public static int TrailingNgCount(IList<HeightReading> readings)
        {
            int count = 0;
            for (int i = readings.Count - 1; i >= 0 && !IsHeightOk(readings[i].Value); i--) count++;
            return count;
        }

        public static double ApplicatorPercent(int hits) { return hits * 100.0 / ApplicatorLife; }

        /// <summary>Run = 정상, Warn = 90 % 이상(경고), Alarm = 100 % 이상(작업 시작 막음).</summary>
        public static StatusKind JudgeApplicator(int hits)
        {
            if (hits >= ApplicatorLife) return StatusKind.Alarm;
            if ((long)hits * 100 >= (long)ApplicatorLife * ApplicatorWarnPercent) return StatusKind.Warn;
            return StatusKind.Run;
        }

        public static decimal DefectRatePercent(int good, int bad)
        {
            int total = good + bad;
            return total == 0 ? 0m : bad * 100m / total;
        }

        /// <summary>한도를 넘을 때만 true(같으면 정상). 표시 반올림 전의 값으로 비교한다.</summary>
        public static bool IsDefectRateOver(int good, int bad)
        {
            return DefectRatePercent(good, bad) > DefectRateLimitPercent;
        }

        public static decimal AchievementPercent(int good, int targetQty)
        {
            return targetQty == 0 ? 0m : good * 100m / targetQty;
        }

        public static bool IsBadge(string code)
        {
            return code.Length == BadgePrefix.Length + 5 && code.StartsWith(BadgePrefix, StringComparison.Ordinal) && AllDigits(code, BadgePrefix.Length, 5);
        }

        public static bool IsForeman(string code)
        {
            return IsBadge(code) && code.StartsWith(ForemanPrefix, StringComparison.Ordinal);
        }

        public static bool IsOrderCode(string code)
        {
            // WO-yyMMdd-nnn
            return code.Length == 13 && code.StartsWith(OrderPrefix, StringComparison.Ordinal) && AllDigits(code, 3, 6) && code[9] == '-' && AllDigits(code, 10, 3);
        }

        public static bool IsApplicatorCode(string code)
        {
            return code.Length == 6 && code.StartsWith(ApplicatorPrefix, StringComparison.Ordinal) && AllDigits(code, 3, 3);
        }

        /// <summary>"WR-AVSS0.5-0123" → "AVSS0.5". 형식이 아니면 null.</summary>
        public static string ParseWireSpec(string code) { return ParseReel(code, WirePrefix); }

        /// <summary>"TR-7116-4152-0456" → "7116-4152". 형식이 아니면 null.</summary>
        public static string ParseTerminalPartNo(string code) { return ParseReel(code, TerminalPrefix); }

        private static string ParseReel(string code, string prefix)
        {
            if (!code.StartsWith(prefix, StringComparison.Ordinal)) return null;
            int middleLength = code.Length - prefix.Length - ReelSerialLength;
            if (middleLength <= 0) return null;
            int dash = code.Length - ReelSerialLength;
            if (code[dash] != '-' || !AllDigits(code, dash + 1, ReelSerialLength - 1)) return null;
            return code.Substring(prefix.Length, middleLength);
        }

        private static bool AllDigits(string s, int start, int length)
        {
            for (int i = start; i < start + length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        // ---- 표시 형식 ----
        public static string Qty(int n) { return n.ToString("#,##0", CultureInfo.InvariantCulture); }
        public static string Height(decimal mm) { return mm.ToString("0.000", CultureInfo.InvariantCulture); }
        public static string Percent(decimal p) { return p.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Percent(double p) { return p.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Date(DateTime t) { return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string Time(DateTime t) { return t.ToString("HH:mm:ss", CultureInfo.InvariantCulture); }
        public static string DateTimeText(DateTime t) { return Date(t) + " " + Time(t); }

        public static string HourRange(DateTime hourStart)
        {
            return hourStart.Hour.ToString("00") + ":00~" + hourStart.AddHours(1).Hour.ToString("00") + ":00";
        }
    }
}
