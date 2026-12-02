using System.Globalization;
using System.Text.RegularExpressions;

namespace BlisterPackOutput.Data
{
    /// <summary>판정 기준과 판정 함수. 화면·표·마감 dialog가 모두 이 함수를 쓴다.</summary>
    internal static class ProductionRules
    {
        public const decimal DefectRateLimit = 0.5m;   // % — 같으면 정상, 넘으면 경고(반올림 전 값으로 비교)
        public const int NormalSpeed = 240;            // 블리스터/분
        public const int LowSpeedPercent = 80;         // 정상의 80 % 미만
        public const int LowSpeedMinutes = 10;         // 10분 이상 이어지면 경고(10분 포함)
        public const int StopReasonMinutes = 5;        // 정지가 5분 이상 이어지면 사유 필요(5분 포함)
        public const string OtherStopReason = "기타";
        public static readonly string[] StopReasons = { "자재 교체", "포맷 교체", "설비 고장", "청소", OtherStopReason };
        public const string QaPrefix = "EMP-7";        // QA 사원증

        private static readonly Regex OrderCode = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex BadgeCode = new Regex(@"^EMP-\d{5}$");

        public static bool IsOrderCode(string code) { return OrderCode.IsMatch(code); }
        public static bool IsBadgeCode(string code) { return BadgeCode.IsMatch(code); }
        public static bool IsQaBadge(string code) { return IsBadgeCode(code) && code.StartsWith(QaPrefix); }

        /// <summary>불량률(%) = 불량 합계 ÷ 총 펀칭 수 × 100. 펀칭 0이면 값 없음.</summary>
        public static decimal? DefectRate(int defects, int punches)
        {
            if (punches <= 0) return null;
            return defects * 100m / punches;
        }

        public static bool RateExceeded(int defects, int punches)
        {
            decimal? rate = DefectRate(defects, punches);
            return rate.HasValue && rate.Value > DefectRateLimit;
        }

        /// <summary>
        /// 불량률 표시 글자. 보통 0.0 %. 한도를 넘었는데 0.0 반올림이 한도 이하로 보이면(0.52 → 0.5) 소수 자리를 늘려 넘은 것이 보이게 한다.
        /// 판정은 항상 원값(RateExceeded)으로 한다. 값 없음은 빈 문자열.
        /// </summary>
        public static string RateText(int defects, int punches)
        {
            decimal? rate = DefectRate(defects, punches);
            if (!rate.HasValue) return "";
            bool exceeded = rate.Value > DefectRateLimit;
            foreach (string format in new[] { "0.0", "0.00", "0.000" })
            {
                string text = rate.Value.ToString(format, CultureInfo.InvariantCulture);
                if (!exceeded || decimal.Parse(text, CultureInfo.InvariantCulture) > DefectRateLimit) return text;
            }
            return rate.Value.ToString("0.0000", CultureInfo.InvariantCulture);
        }

        public static bool SpeedLow(int speed, int lowMinutes)
        {
            return speed * 100 < NormalSpeed * LowSpeedPercent && lowMinutes >= LowSpeedMinutes;
        }
    }
}
