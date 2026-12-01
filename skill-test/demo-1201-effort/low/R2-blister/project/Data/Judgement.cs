using System.Globalization;

namespace BlisterPackOutput.Data
{
    /// <summary>판정·표시 기준 한 곳(요구사항서 6·9절). 상태 문구, 표, 카드, 마감 dialog가 모두 이 함수를 쓴다.</summary>
    internal static class Judgement
    {
        /// <summary>불량률 한도 0.5 %. 같으면 정상, 초과만 경고. 반올림 전 값으로 비교(정수 곱셈).</summary>
        public const double RateLimitPercent = 0.5;
        private const int LimitPerMille = 5;

        public const int NormalSpeed = 240;          // 블리스터/분
        private const int SlowPercent = 80;          // 정상의 80 % 미만
        public const int SlowMinutesLimit = 10;      // 이 시간 이상 이어지면 경고

        public static bool OverLimit(int defects, int punched)
        {
            return punched > 0 && (long)defects * 1000 > (long)punched * LimitPerMille;
        }

        public static double Rate(int defects, int punched)
        {
            return punched == 0 ? 0 : 100.0 * defects / punched;
        }

        public static bool IsSlow(int speedPerMin, int slowMinutes)
        {
            return speedPerMin * 100 < NormalSpeed * SlowPercent && slowMinutes >= SlowMinutesLimit;
        }

        public static string Qty(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Pct(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
