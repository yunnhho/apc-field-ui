using System;
using System.Collections.Generic;
using System.Globalization;

namespace CellMatchStack.Data
{
    /// <summary>검사 이력에서 셀 ID로 받는 측정값.</summary>
    internal sealed class CellMeasurement
    {
        public CellMeasurement(decimal voltage, decimal resistance) { Voltage = voltage; Resistance = resistance; }
        public readonly decimal Voltage;      // V
        public readonly decimal Resistance;   // mΩ
    }

    /// <summary>지그 자리에 놓인 셀 하나와 그 판정 결과(만든 뒤 바뀌지 않는다).</summary>
    internal sealed class StackedCell
    {
        public StackedCell(int slot, string cellId, decimal voltage, decimal resistance, decimal voltageDevMv, decimal resistanceDev,
            bool accepted, string shortReason, string detail)
        {
            Slot = slot; CellId = cellId; Voltage = voltage; Resistance = resistance;
            VoltageDevMv = voltageDevMv; ResistanceDev = resistanceDev;
            Accepted = accepted; ShortReason = shortReason; Detail = detail;
        }
        public readonly int Slot;
        public readonly string CellId;
        public readonly decimal Voltage;          // V
        public readonly decimal Resistance;       // mΩ
        public readonly decimal VoltageDevMv;     // 기준 셀 대비 mV
        public readonly decimal ResistanceDev;    // 기준 셀 대비 mΩ
        public readonly bool Accepted;
        public readonly string ShortReason;       // 표용 짧은 사유 ("전압 편차"), 통과면 ""
        public readonly string Detail;            // 판정판용 사유 ("전압 편차 +7.0 mV (±5.0)"), 통과면 ""
    }

    /// <summary>적층 판정 기준과 판정 함수 하나. 표·막대·판정판·dialog가 모두 이 결과를 쓴다.</summary>
    internal static class StackRules
    {
        public const int SlotCount = 12;
        public const decimal VoltageMin = 3.600m, VoltageMax = 3.700m;          // V, 절대 범위(경계 포함 OK)
        public const decimal ResistanceMin = 0.80m, ResistanceMax = 1.20m;      // mΩ, 절대 범위(경계 포함 OK)
        public const decimal VoltageTolMv = 5.0m;                               // 기준 셀 대비 ±mV(경계 포함 OK)
        public const decimal ResistanceTol = 0.05m;                             // 기준 셀 대비 ±mΩ(경계 포함 OK)
        public const decimal BarMaxMv = 10.0m;                                  // 편차 막대 눈금 끝

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Volt(decimal v) { return v.ToString("0.000", Inv); }
        public static string Res(decimal r) { return r.ToString("0.00", Inv); }
        public static string DevMv(decimal d) { return d.ToString("+0.0;-0.0;0.0", Inv); }
        public static string DevRes(decimal d) { return d.ToString("+0.00;-0.00;0.00", Inv); }

        /// <summary>stack의 다음 자리에 셀을 놓았을 때의 결과. 기준 셀 = stack[0](이미 통과한 셀).</summary>
        public static StackedCell Place(IList<StackedCell> stack, string cellId, decimal voltage, decimal resistance)
        {
            int slot = stack.Count + 1;
            bool hasRef = stack.Count > 0;
            decimal dv = hasRef ? (voltage - stack[0].Voltage) * 1000m : 0m;
            decimal dr = hasRef ? resistance - stack[0].Resistance : 0m;

            string shortReason = "", detail = "";
            if (Contains(stack, cellId)) { shortReason = "중복 스캔"; detail = "이미 스캔한 셀 ID"; }
            else if (voltage < VoltageMin || voltage > VoltageMax)
            { shortReason = "전압 범위 밖"; detail = "전압 " + Volt(voltage) + " V (범위 " + Volt(VoltageMin) + "~" + Volt(VoltageMax) + ")"; }
            else if (resistance < ResistanceMin || resistance > ResistanceMax)
            { shortReason = "저항 범위 밖"; detail = "내부저항 " + Res(resistance) + " mΩ (범위 " + Res(ResistanceMin) + "~" + Res(ResistanceMax) + ")"; }
            else if (Math.Abs(dv) > VoltageTolMv)
            { shortReason = "전압 편차"; detail = "전압 편차 " + DevMv(dv) + " mV (±" + VoltageTolMv.ToString("0.0", Inv) + ")"; }
            else if (Math.Abs(dr) > ResistanceTol)
            { shortReason = "저항 편차"; detail = "저항 편차 " + DevRes(dr) + " mΩ (±" + ResistanceTol.ToString("0.00", Inv) + ")"; }

            return new StackedCell(slot, cellId, voltage, resistance, dv, dr, shortReason.Length == 0, shortReason, detail);
        }

        private static bool Contains(IList<StackedCell> stack, string cellId)
        {
            foreach (StackedCell c in stack) if (c.CellId == cellId) return true;
            return false;
        }

        /// <summary>통과한 셀의 전압 편차 절댓값 최댓값(mV).</summary>
        public static decimal MaxAbsDevMv(IList<StackedCell> stack)
        {
            decimal max = 0m;
            foreach (StackedCell c in stack) if (c.Accepted && Math.Abs(c.VoltageDevMv) > max) max = Math.Abs(c.VoltageDevMv);
            return max;
        }

        public static int AcceptedCount(IList<StackedCell> stack)
        {
            int n = 0;
            foreach (StackedCell c in stack) if (c.Accepted) n++;
            return n;
        }

        public static bool HasRejected(IList<StackedCell> stack)
        {
            foreach (StackedCell c in stack) if (!c.Accepted) return true;
            return false;
        }

        /// <summary>적층 확정을 막는 이유. 막을 일이 없으면 "". 화면 버튼과 dialog가 같은 글을 쓴다.</summary>
        public static string ConfirmBlockReason(IList<StackedCell> stack)
        {
            if (HasRejected(stack)) return "거부 셀을 빼야 확정 가능";
            int n = AcceptedCount(stack);
            return n < SlotCount ? "적층 " + n + "/" + SlotCount + " · " + (SlotCount - n) + "장 더 필요" : "";
        }
    }
}
