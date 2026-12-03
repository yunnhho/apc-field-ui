using System;

namespace BlisterPackOutput.Data
{
    /// <summary>판정 기준과 서식. 한도·바코드 형식은 여기 상수에만 둔다.</summary>
    internal static class PackRules
    {
        /// <summary>불량률 한도 0.5 % = 5 ‰. 정수로 비교해 반올림 전 값과 같다(같으면 정상).</summary>
        public const int DefectLimitPermille = 5;
        public const string DefectLimitText = "0.5";
        public const int SpeedNormal = 240;          // 블리스터/분
        public const int SpeedWarnPercent = 80;      // 정상의 80 % 미만
        public const int SpeedWarnMinutes = 10;      // 이 시간 이상 이어지면 경고
        public const int SapRetryCount = 3;
        public const string WorkOrderPattern = @"^WO-\d{6}-\d{3}$";
        public const string BadgePattern = @"^EMP-\d{5}$";
        public const string QaPrefix = "EMP-7";
        public const string ReleasedStatus = "REL";

        public static bool IsOverLimit(int defects, int totalPunched)
        {
            return (long)defects * 1000 > (long)totalPunched * DefectLimitPermille;
        }

        public static double RatePercent(int defects, int totalPunched)
        {
            return totalPunched <= 0 ? 0 : defects * 100.0 / totalPunched;
        }

        public static bool IsSlow(int speedPerMinute, int lowMinutes)
        {
            return speedPerMinute * 100 < SpeedNormal * SpeedWarnPercent && lowMinutes >= SpeedWarnMinutes;
        }

        public static bool IsQaBadge(string code) { return code.StartsWith(QaPrefix, StringComparison.Ordinal); }

        public static string Count(int n) { return n.ToString("#,0"); }
        public static string Pct(double p) { return p.ToString("0.0"); }

        public static string HourLabel(DateTime start, DateTime end)
        {
            return start.ToString("HH:mm") + "~" + end.ToString("HH:mm");
        }
    }
}
