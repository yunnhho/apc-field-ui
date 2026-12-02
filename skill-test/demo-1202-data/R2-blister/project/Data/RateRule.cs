using System.Globalization;

namespace BlisterPackOutput.Data
{
    /// <summary>불량률 판정 하나. 카드·판정판·시간대 표·마감 dialog가 모두 이 함수를 쓴다(정수 그대로 비교, 반올림은 표시만).</summary>
    internal static class RateRule
    {
        /// <summary>불량률 한도 (%). 같으면 정상, 초과면 경고.</summary>
        public const decimal LimitPercent = 0.5m;

        public static decimal Percent(int defects, int punched)
        {
            return punched <= 0 ? 0m : defects * 100m / punched;
        }

        public static bool IsOver(int defects, int punched)
        {
            return punched > 0 && Percent(defects, punched) > LimitPercent;
        }

        /// <summary>0.0 형식. 한도 초과인데 반올림하면 한도와 같아 보이면 소수 둘째 자리까지.</summary>
        public static string Text(int defects, int punched)
        {
            decimal rate = Percent(defects, punched);
            string text = rate.ToString("0.0", CultureInfo.InvariantCulture);
            if (IsOver(defects, punched) && decimal.Parse(text, CultureInfo.InvariantCulture) <= LimitPercent)
                return rate.ToString("0.00", CultureInfo.InvariantCulture);
            return text;
        }
    }
}
