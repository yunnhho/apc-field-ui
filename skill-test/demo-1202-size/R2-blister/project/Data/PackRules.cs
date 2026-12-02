using System.Globalization;
using System.Text.RegularExpressions;

namespace BlisterPackOutput.Data
{
    /// <summary>요구사항서의 판정 기준과 바코드 형식. 화면·dialog·표가 모두 이 판정 함수를 쓴다.</summary>
    internal static class PackRules
    {
        public const decimal DefectLimitPercent = 0.5m;   // 6절: 같으면 정상, 초과면 경고
        public const int NormalSpeed = 240;               // 5절: 블리스터/분
        public const decimal SlowSpeedRatio = 0.8m;       // 6절: 정상의 80 % 미만
        public const int SlowMinutes = 10;                // 6절: 10분 이상 이어지면 경고
        public const int SubmitRetries = 3;               // 8절: SAP 저장 재시도 횟수

        private static readonly Regex OrderPattern = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        public static bool IsOrderCode(string code) { return OrderPattern.IsMatch(code); }
        public static bool IsBadge(string code) { return BadgePattern.IsMatch(code); }
        public static bool IsQaBadge(string code) { return IsBadge(code) && code.StartsWith("EMP-7"); }

        /// <summary>불량률 = 불량 ÷ 총 펀칭 × 100, 반올림 전 값으로 비교.</summary>
        public static bool IsOverLimit(int defects, int punched)
        {
            return punched > 0 && defects * 100m / punched > DefectLimitPercent;
        }

        public static bool IsSlow(int speedPerMinute) { return speedPerMinute < NormalSpeed * SlowSpeedRatio; }

        public static bool IsSlowWarning(MachineStatus m) { return m.Running && IsSlow(m.SpeedPerMinute) && m.SlowMinutes >= SlowMinutes; }

        /// <summary>표시용 불량률. 반올림하면 한도 초과가 가려질 때(0.54 → 0.5)만 소수 둘째 자리까지 보인다.</summary>
        public static string FormatRate(int defects, int punched)
        {
            if (punched <= 0) return "";
            decimal rate = defects * 100m / punched;
            string text = rate.ToString("0.0", CultureInfo.InvariantCulture);
            if (IsOverLimit(defects, punched) && decimal.Parse(text, CultureInfo.InvariantCulture) <= DefectLimitPercent)
                return rate.ToString("0.00", CultureInfo.InvariantCulture);
            return text;
        }

        public static string Count(int value) { return value.ToString("#,0", CultureInfo.InvariantCulture); }
    }
}
