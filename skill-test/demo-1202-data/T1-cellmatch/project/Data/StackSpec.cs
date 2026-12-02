using System;
using System.Globalization;

namespace CellMatchStack.Data
{
    /// <summary>한 셀의 판정 결과. Reason == null 이면 OK. 틀린 항목 플래그는 표에서 해당 칸을 강조하는 데 쓴다.</summary>
    internal sealed class CellVerdict
    {
        public readonly string Reason;
        public readonly bool Duplicate, VoltageRange, ResistanceRange, VoltageDeviation, ResistanceDeviation;
        public readonly decimal? VoltageDevMv, ResistanceDev;

        public CellVerdict(string reason, bool duplicate, bool voltageRange, bool resistanceRange,
            bool voltageDeviation, bool resistanceDeviation, decimal? voltageDevMv, decimal? resistanceDev)
        {
            Reason = reason;
            Duplicate = duplicate;
            VoltageRange = voltageRange;
            ResistanceRange = resistanceRange;
            VoltageDeviation = voltageDeviation;
            ResistanceDeviation = resistanceDeviation;
            VoltageDevMv = voltageDevMv;
            ResistanceDev = resistanceDev;
        }

        public bool Ok { get { return Reason == null; } }

        /// <summary>표 판정 칸용: 괄호 속 기준값을 뺀 짧은 사유(기준값은 판정판에 있다).</summary>
        public string Brief { get { int cut = Reason == null ? -1 : Reason.IndexOf(" ("); return cut < 0 ? Reason : Reason.Substring(0, cut); } }
    }

    /// <summary>
    /// 적층 기준값과 판정 함수. 판정은 항상 Judge 하나만 쓴다(판정판·표·막대·dialog 모두).
    /// 경계값은 모두 포함(OK). 원시 값(decimal)으로 비교하고 반올림은 표시에서만 한다.
    /// </summary>
    internal static class StackSpec
    {
        public const int SlotCount = 12;
        public const decimal VoltageMin = 3.600m, VoltageMax = 3.700m;          // V, 기준 셀과 무관한 절대 범위
        public const decimal ResistanceMin = 0.80m, ResistanceMax = 1.20m;      // mΩ
        public const decimal VoltageDevMaxMv = 5.0m;                            // ±mV, 기준 셀 대비
        public const decimal ResistanceDevMax = 0.05m;                          // ±mΩ, 기준 셀 대비

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>reference == null 이면 첫 셀(편차 검사 없음, 절대 범위 안이면 편차 0).</summary>
        public static CellVerdict Judge(CellMeasurement m, CellMeasurement reference, bool duplicate)
        {
            bool vRange = m.Voltage < VoltageMin || m.Voltage > VoltageMax;
            bool rRange = m.Resistance < ResistanceMin || m.Resistance > ResistanceMax;
            decimal? vDev = reference != null ? (decimal?)((m.Voltage - reference.Voltage) * 1000m) : (vRange || rRange ? (decimal?)null : 0m);
            decimal? rDev = reference != null ? (decimal?)(m.Resistance - reference.Resistance) : (vRange || rRange ? (decimal?)null : 0m);
            bool vBad = vDev.HasValue && Math.Abs(vDev.Value) > VoltageDevMaxMv;
            bool rBad = rDev.HasValue && Math.Abs(rDev.Value) > ResistanceDevMax;

            string reason = null;
            if (duplicate) reason = "중복 스캔 (같은 셀 ID가 지그에 있음)";
            else if (vRange) reason = "전압 " + VoltageText(m.Voltage) + " V " + (m.Voltage > VoltageMax ? "상한 초과 (상한 " + VoltageMax.ToString("0.000", Inv) : "하한 미만 (하한 " + VoltageMin.ToString("0.000", Inv)) + ")";
            else if (rRange) reason = "내부저항 " + ResistanceText(m.Resistance) + " mΩ " + (m.Resistance > ResistanceMax ? "상한 초과 (상한 " + ResistanceMax.ToString("0.00", Inv) : "하한 미만 (하한 " + ResistanceMin.ToString("0.00", Inv)) + ")";
            else if (vBad) reason = "전압 편차 " + VoltageDevText(vDev.Value) + " mV 범위 밖 (±" + VoltageDevMaxMv.ToString("0.0", Inv) + ")";
            else if (rBad) reason = "저항 편차 " + ResistanceDevText(rDev.Value) + " mΩ 범위 밖 (±" + ResistanceDevMax.ToString("0.00", Inv) + ")";
            return new CellVerdict(reason, duplicate, vRange, rRange, vBad, rBad, vDev, rDev);
        }

        public static string VoltageText(decimal v) { return Fit(v, 3, VoltageMin, VoltageMax); }
        public static string ResistanceText(decimal r) { return Fit(r, 2, ResistanceMin, ResistanceMax); }
        public static string VoltageDevText(decimal mv) { return Signed(mv, 1, VoltageDevMaxMv); }
        public static string ResistanceDevText(decimal mohm) { return Signed(mohm, 2, ResistanceDevMax); }

        // 반올림하면 범위 안으로 보이는데 실제로는 밖이면 한 자리 더 보인다
        private static string Fit(decimal v, int decimals, decimal min, decimal max)
        {
            decimal rounded = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
            bool hidden = (v < min || v > max) && rounded >= min && rounded <= max;
            return v.ToString("0." + new string('0', hidden ? decimals + 1 : decimals), Inv);
        }

        private static string Signed(decimal v, int decimals, decimal limit)
        {
            decimal rounded = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
            if (Math.Abs(v) > limit && Math.Abs(rounded) <= limit) decimals++;
            string zeros = "0." + new string('0', decimals);
            return v.ToString("+" + zeros + ";-" + zeros + ";" + zeros, Inv);
        }
    }
}
