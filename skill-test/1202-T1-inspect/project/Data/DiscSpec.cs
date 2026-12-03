using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DiscFinalCheck.Data
{
    /// <summary>측정 한 건(읽기 전용 값 객체). 판정은 DiscSpec이 원값으로 한다.</summary>
    internal sealed class DiscMeasurement
    {
        public readonly string Serial;
        public readonly DateTime Time;
        public readonly decimal Outer, Thickness, Runout, Parallelism;

        public DiscMeasurement(string serial, DateTime time, decimal outer, decimal thickness, decimal runout, decimal parallelism)
        {
            Serial = serial; Time = time; Outer = outer; Thickness = thickness; Runout = runout; Parallelism = parallelism;
        }
    }

    /// <summary>NG 항목 하나와 화면에 보일 이유 글.</summary>
    internal sealed class Fault
    {
        public readonly string Item, Reason;
        public Fault(string item, string reason) { Item = item; Reason = reason; }
    }

    /// <summary>검사 기준과 판정. 항목마다 판정 함수 하나 — 판정판·카드·이력·dialog가 모두 이것을 쓴다.</summary>
    internal static class DiscSpec
    {
        public const decimal OuterNominal = 280.00m, OuterTolerance = 0.10m;
        public const decimal ThicknessNominal = 22.00m, ThicknessTolerance = 0.05m;
        public const decimal RunoutMax = 0.030m, ParallelismMax = 0.010m;
        public const decimal RateWarnPercent = 2.0m;   // 불량률이 이 값을 넘으면 경고(같으면 정상)
        public const string ChiefBadgePrefix = "EMP-9";
        public const string BadgePrefix = "EMP-";

        private static readonly Regex SerialPattern = new Regex(@"^BD-\d{6}-\d{4}$");
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        public static bool IsSerial(string code) { return SerialPattern.IsMatch(code); }
        public static bool IsBadge(string code) { return BadgePattern.IsMatch(code); }
        public static bool IsChiefBadge(string code) { return IsBadge(code) && code.StartsWith(ChiefBadgePrefix, StringComparison.Ordinal); }

        public static Fault OuterFault(decimal v)
        {
            return Check("외경", v, OuterNominal - OuterTolerance, OuterNominal + OuterTolerance, "0.00");
        }

        public static Fault ThicknessFault(decimal v)
        {
            return Check("두께", v, ThicknessNominal - ThicknessTolerance, ThicknessNominal + ThicknessTolerance, "0.00");
        }

        public static Fault RunoutFault(decimal v) { return Check("런아웃", v, null, RunoutMax, "0.000"); }

        public static Fault ParallelismFault(decimal v) { return Check("평행도", v, null, ParallelismMax, "0.000"); }

        /// <summary>NG 항목 목록(화면 순서). 비어 있으면 OK.</summary>
        public static List<Fault> Faults(DiscMeasurement m)
        {
            var list = new List<Fault>();
            foreach (var f in new[] { OuterFault(m.Outer), ThicknessFault(m.Thickness), RunoutFault(m.Runout), ParallelismFault(m.Parallelism) })
                if (f != null) list.Add(f);
            return list;
        }

        /// <summary>불량률 %(원값). 검사 0건이면 null.</summary>
        public static decimal? Rate(int total, int ng)
        {
            if (total == 0) return null;
            return 100m * ng / total;
        }

        public static bool RateWarns(decimal? rate) { return rate.HasValue && rate.Value > RateWarnPercent; }

        // 경계 포함 OK: 상한과 같으면 OK, 넘으면 NG(하한도 같음)
        private static Fault Check(string item, decimal v, decimal? lo, decimal hi, string format)
        {
            var inv = CultureInfo.InvariantCulture;
            if (v > hi) return new Fault(item, item + " 상한 초과 " + v.ToString(format, inv) + " mm (상한 " + hi.ToString(format, inv) + ")");
            if (lo.HasValue && v < lo.Value) return new Fault(item, item + " 하한 미달 " + v.ToString(format, inv) + " mm (하한 " + lo.Value.ToString(format, inv) + ")");
            return null;
        }
    }
}
