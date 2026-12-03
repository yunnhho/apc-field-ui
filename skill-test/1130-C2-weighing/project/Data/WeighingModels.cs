using System;
using System.Globalization;

namespace RubberWeighing.Data
{
    /// <summary>레시피의 원료 한 종(읽기 전용).</summary>
    internal sealed class Material
    {
        public readonly string Name;
        public readonly string Code;      // LOT 중간 코드: NBR, CB, OIL, ZNO, STA, SUL
        public readonly decimal Target;   // kg

        public Material(string name, string code, decimal target)
        {
            Name = name;
            Code = code;
            Target = target;
        }
    }

    /// <summary>확정된 계량 한 건(읽기 전용).</summary>
    internal sealed class WeighingResult
    {
        public readonly decimal Actual;
        public readonly string Lot;
        public readonly string Badge;
        public readonly DateTime Time;

        public WeighingResult(decimal actual, string lot, string badge, DateTime time)
        {
            Actual = actual;
            Lot = lot;
            Badge = badge;
            Time = time;
        }
    }

    internal enum Verdict { Under, Ok, Over }

    /// <summary>허용 오차와 판정. 화면·dialog·표가 모두 이 한 곳을 쓴다.</summary>
    internal static class WeighingRules
    {
        // 1 kg 이상 ±0.5 %, 1 kg 미만 ±2.0 %. 경계 포함 OK.
        private const decimal ToleranceAtOrAboveOneKg = 0.005m;
        private const decimal ToleranceBelowOneKg = 0.02m;
        private const decimal OneKg = 1m;

        public static decimal Tolerance(decimal target) { return target >= OneKg ? ToleranceAtOrAboveOneKg : ToleranceBelowOneKg; }
        public static decimal Low(decimal target) { return target * (1m - Tolerance(target)); }
        public static decimal High(decimal target) { return target * (1m + Tolerance(target)); }

        public static Verdict Judge(decimal target, decimal actual)
        {
            if (actual < Low(target)) return Verdict.Under;
            if (actual > High(target)) return Verdict.Over;
            return Verdict.Ok;
        }

        /// <summary>저울 눈금 단위: 1 kg 이상 0.01, 미만 0.001.</summary>
        public static decimal Resolution(decimal target) { return target >= OneKg ? 0.01m : 0.001m; }

        public static string Format(decimal target, decimal value)
        {
            return value.ToString(target >= OneKg ? "0.00" : "0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>눈금으로 읽을 수 있는 합격 하한(허용 하한을 눈금 단위로 올림).</summary>
        public static decimal ReadableLow(decimal target)
        {
            decimal r = Resolution(target);
            return Math.Ceiling(Low(target) / r) * r;
        }

        /// <summary>눈금으로 읽을 수 있는 합격 상한(내림).</summary>
        public static decimal ReadableHigh(decimal target)
        {
            decimal r = Resolution(target);
            return Math.Floor(High(target) / r) * r;
        }

        private const decimal FineResolution = 0.001m;
        private const int MinReadableSteps = 2;

        /// <summary>허용 폭이 눈금 2칸보다 좁으면 소수 셋째 자리로 보인다(범위가 한 값으로 보이지 않게). 판정은 계산값 기준.</summary>
        public static string RangeText(decimal target)
        {
            decimal low = ReadableLow(target), high = ReadableHigh(target);
            if (high - low < MinReadableSteps * Resolution(target))
            {
                low = Math.Ceiling(Low(target) / FineResolution) * FineResolution;
                high = Math.Floor(High(target) / FineResolution) * FineResolution;
                return low.ToString("0.000", CultureInfo.InvariantCulture) + " ~ " + high.ToString("0.000", CultureInfo.InvariantCulture);
            }
            return Format(target, low) + " ~ " + Format(target, high);
        }

        public static string ErrorText(decimal target, decimal actual)
        {
            decimal pct = (actual - target) / target * 100m;
            return (pct > 0 ? "+" : "") + pct.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
