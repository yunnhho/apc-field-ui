using System.Globalization;

namespace BlisterPackOutput.Data
{
    /// <summary>판정 한 곳: 불량률 한도와 속도 저하. 상태 문구·판정판·마감 dialog가 모두 이 함수를 쓴다.</summary>
    internal static class PackJudge
    {
        /// <summary>불량률 한도(%). 반올림 전 값이 이 값을 넘으면 경고, 같으면 정상.</summary>
        public const decimal DefectRateLimit = 0.5m;
        public const int NormalSpeed = 240;          // 블리스터/분
        public const int LowSpeedPercent = 80;       // 정상의 80 % 미만이
        public const int LowSpeedMinutes = 10;       // 10분 이상 이어지면 경고

        public static decimal Rate(int defects, int punched) { return punched == 0 ? 0m : 100m * defects / punched; }

        public static bool IsOverLimit(int defects, int punched) { return Rate(defects, punched) > DefectRateLimit; }

        public static bool IsSpeedLow(int speedPerMin, int lowSpeedMinutes)
        {
            return speedPerMin * 100 < NormalSpeed * LowSpeedPercent && lowSpeedMinutes >= LowSpeedMinutes;
        }

        public static string Percent(decimal value) { return value.ToString("0.0", CultureInfo.InvariantCulture); }

        public static string Count(int value) { return value.ToString("#,0", CultureInfo.InvariantCulture); }
    }
}
