using System.Globalization;
using System.Text.RegularExpressions;

namespace RubberWeighing.Data
{
    internal enum WeighVerdict { Under, Within, Over }

    /// <summary>원료 한 종: 불변 값 객체.</summary>
    internal sealed class MaterialLine
    {
        public readonly string Code;
        public readonly string Name;
        public readonly decimal Target;

        public MaterialLine(string code, string name, decimal target)
        {
            Code = code;
            Name = name;
            Target = target;
        }
    }

    /// <summary>계량 판정 규칙. 상태 문구·램프·막대·표·dialog가 모두 이 함수들을 쓴다.</summary>
    internal static class WeighRules
    {
        // 허용 오차: 1 kg 이상 ±0.5 %, 1 kg 미만 ±2.0 % (경계 포함 OK)
        private const decimal HeavyLimitKg = 1m, HeavyTolerance = 0.005m, LightTolerance = 0.02m;
        private static readonly Regex LotPattern = new Regex(@"^ML-([A-Z]+)-\d{6}-\d{2}$");
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        public static decimal Tolerance(decimal target) { return target >= HeavyLimitKg ? HeavyTolerance : LightTolerance; }
        public static decimal Low(decimal target) { return target * (1 - Tolerance(target)); }
        public static decimal High(decimal target) { return target * (1 + Tolerance(target)); }

        public static WeighVerdict Judge(decimal target, decimal actual)
        {
            if (actual < Low(target)) return WeighVerdict.Under;
            return actual > High(target) ? WeighVerdict.Over : WeighVerdict.Within;
        }

        /// <summary>오차 % (실측 - 목표) / 목표.</summary>
        public static decimal ErrorPercent(decimal target, decimal actual) { return (actual - target) / target * 100m; }

        /// <summary>무게 표시: 1 kg 이상 원료 0.00, 미만 0.000 (목표 기준으로 같은 원료는 같은 자릿수).</summary>
        public static string Weight(decimal target, decimal value)
        {
            return value.ToString(target >= HeavyLimitKg ? "0.00" : "0.000", CultureInfo.InvariantCulture);
        }

        public static string Error(decimal target, decimal actual)
        {
            return ErrorPercent(target, actual).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>LOT 형식과 원료코드가 현재 원료와 맞는지. 맞지 않으면 reason에 화면에 보일 문구.</summary>
        public static bool CheckLot(string lot, MaterialLine line, out string reason)
        {
            var m = LotPattern.Match(lot ?? "");
            if (!m.Success) { reason = "원료 LOT 형식이 아닙니다 · " + lot; return false; }
            if (m.Groups[1].Value != line.Code) { reason = line.Name + " LOT이 아닙니다 · " + lot; return false; }
            reason = "";
            return true;
        }

        public static bool IsBadge(string code) { return BadgePattern.IsMatch(code ?? ""); }
    }
}
