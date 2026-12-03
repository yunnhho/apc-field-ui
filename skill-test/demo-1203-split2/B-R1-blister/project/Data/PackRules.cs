using System.Globalization;

namespace BlisterPackOutput.Data
{
    /// <summary>판정 기준과 판정 함수. 불량률·속도 판정은 모두 여기 한 곳을 쓴다(카드·판정판·표·마감 dialog 공통).</summary>
    internal static class PackRules
    {
        /// <summary>불량률 한도 0.5 %. 같으면 정상, 넘으면 초과(반올림 전 값 비교).</summary>
        public const double DefectRateLimitPercent = 0.5;
        private const int LimitPermille = 5;          // 0.5 % = 5 / 1000 — 정수로 비교해 부동소수 오차를 피한다
        public const double SpeedWarnShare = 0.8;     // 정상 속도의 80 % 미만
        public const int SpeedWarnMinutes = 10;       // 10분 이상 이어지면 경고

        public static bool IsOverLimit(long defects, long punch) { return defects * 1000 > punch * LimitPermille; }

        public static double RatePercent(long defects, long punch) { return punch <= 0 ? 0 : defects * 100.0 / punch; }

        public static double AchievePercent(long goodBlisters, long targetBlisters) { return targetBlisters <= 0 ? 0 : goodBlisters * 100.0 / targetBlisters; }

        public static bool IsSpeedWarning(SpeedInfo s)
        {
            return s.Current < s.Normal * SpeedWarnShare && s.LowMinutes >= SpeedWarnMinutes;
        }

        public static string Count(long n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }

        public static string Percent(double p) { return p.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
