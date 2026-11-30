using System.Globalization;
using System.Text.RegularExpressions;

namespace BlisterPackOutput.Views
{
    /// <summary>포장 실적 규칙(한도·형식). 메인 화면과 마감 dialog가 같은 판정을 쓴다.</summary>
    internal static class PackRules
    {
        /// <summary>불량률 한도(%). 같으면 정상, 넘으면 경고·QA 승인.</summary>
        public const double DefectRateLimitPercent = 0.5;
        private const string QaPrefix = "EMP-7";

        public static bool IsWorkOrderCode(string code) { return Regex.IsMatch(code ?? "", @"^WO-\d{6}-\d{3}$"); }

        public static bool IsBadge(string code) { return Regex.IsMatch(code ?? "", @"^EMP-\d{5}$"); }

        public static bool IsQaBadge(string code) { return IsBadge(code) && code.StartsWith(QaPrefix); }

        /// <summary>불량률 % = 불량 / (양품 + 불량). 수량이 없으면 0.</summary>
        public static double DefectRatePercent(int good, int defect)
        {
            int total = good + defect;
            return total == 0 ? 0 : 100.0 * defect / total;
        }

        public static bool IsOverLimit(int good, int defect) { return DefectRatePercent(good, defect) > DefectRateLimitPercent; }

        public static string Count(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }

        public static string Percent(double p) { return p.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
