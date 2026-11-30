using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CellMatchStack.Data
{
    /// <summary>검사 이력에서 받은 셀 측정값(읽기 전용).</summary>
    internal sealed class CellMeasurement
    {
        public CellMeasurement(string cellId, decimal voltageV, decimal resistanceMohm)
        {
            CellId = cellId;
            VoltageV = voltageV;
            ResistanceMohm = resistanceMohm;
        }

        public string CellId { get; }
        public decimal VoltageV { get; }
        public decimal ResistanceMohm { get; }
    }

    /// <summary>현재 모듈에 이미 스캔된 셀 한 건(재시작 복원용).</summary>
    internal sealed class ScanRecord
    {
        public ScanRecord(string cellId, DateTime time) { CellId = cellId; Time = time; }
        public string CellId { get; }
        public DateTime Time { get; }
    }

    internal enum RejectKind { None, VoltageRange, ResistanceRange, VoltageDeviation, ResistanceDeviation }

    /// <summary>자리에 놓인 셀과 그 판정(읽기 전용). 편차는 기준 셀이 없으면 null.</summary>
    internal sealed class StackedCell
    {
        public StackedCell(string cellId, DateTime time, decimal voltageV, decimal resistanceMohm,
            decimal? voltageDevMv, decimal? resistanceDevMohm, RejectKind reject, string reason, string shortReason)
        {
            CellId = cellId; Time = time; VoltageV = voltageV; ResistanceMohm = resistanceMohm;
            VoltageDevMv = voltageDevMv; ResistanceDevMohm = resistanceDevMohm;
            Reject = reject; Reason = reason; ShortReason = shortReason;
        }

        public string CellId { get; }
        public DateTime Time { get; }
        public decimal VoltageV { get; }
        public decimal ResistanceMohm { get; }
        public decimal? VoltageDevMv { get; }
        public decimal? ResistanceDevMohm { get; }
        public RejectKind Reject { get; }
        /// <summary>판정판용 전체 사유(한계 포함). 거부가 아니면 "".</summary>
        public string Reason { get; }
        /// <summary>표용 짧은 사유. 거부가 아니면 "".</summary>
        public string ShortReason { get; }
        public bool Ok { get { return Reject == RejectKind.None; } }
    }

    /// <summary>셀 판정 규칙 한 곳. 판정판·표·막대·확정 dialog가 모두 이 함수의 결과만 쓴다.</summary>
    internal static class CellJudge
    {
        public const int SlotCount = 12;
        // 셀 자체 한계(기준과 무관). 경계값 포함 OK.
        public const decimal VoltageMinV = 3.600m, VoltageMaxV = 3.700m;
        public const decimal ResistanceMinMohm = 0.80m, ResistanceMaxMohm = 1.20m;
        // 기준 셀(첫 번째로 쌓은 셀) 대비 매칭 범위. 경계값 포함 OK.
        public const decimal VoltageDevLimitMv = 5.0m, ResistanceDevLimitMohm = 0.05m;

        private static readonly Regex CellIdPattern = new Regex(@"^CL-\d{6}-\d{6}$");
        private static readonly Regex EmployeePattern = new Regex(@"^EMP-\d{5}$");

        public static bool IsCellId(string code) { return CellIdPattern.IsMatch(code ?? ""); }
        public static bool IsEmployeeId(string code) { return EmployeePattern.IsMatch(code ?? ""); }

        /// <summary>stack에 이미 쌓인 셀 기준으로 m을 판정한다(stack은 바꾸지 않는다).</summary>
        public static StackedCell Judge(CellMeasurement m, DateTime time, IList<StackedCell> stack)
        {
            StackedCell reference = stack.Count > 0 && stack[0].Ok ? stack[0] : null;
            decimal? dv = null, dr = null;
            if (stack.Count == 0) { dv = 0m; dr = 0m; }   // 이 셀이 기준 셀
            else if (reference != null)
            {
                dv = (m.VoltageV - reference.VoltageV) * 1000m;
                dr = m.ResistanceMohm - reference.ResistanceMohm;
            }

            RejectKind kind = RejectKind.None;
            string reason = "", shortReason = "";
            if (m.VoltageV < VoltageMinV || m.VoltageV > VoltageMaxV)
            {
                kind = RejectKind.VoltageRange;
                reason = "전압 " + m.VoltageV.ToString("0.000", CultureInfo.InvariantCulture) + " V 범위 밖 (3.600 ~ 3.700)";
                shortReason = "전압 범위 밖";
            }
            else if (m.ResistanceMohm < ResistanceMinMohm || m.ResistanceMohm > ResistanceMaxMohm)
            {
                kind = RejectKind.ResistanceRange;
                reason = "내부저항 " + m.ResistanceMohm.ToString("0.00", CultureInfo.InvariantCulture) + " mΩ 범위 밖 (0.80 ~ 1.20)";
                shortReason = "저항 범위 밖";
            }
            else if (dv.HasValue && Math.Abs(dv.Value) > VoltageDevLimitMv)
            {
                kind = RejectKind.VoltageDeviation;
                reason = "전압 편차 " + Signed(dv.Value, "0.0") + " mV (기준 ±5.0)";
                shortReason = "전압 편차 " + Signed(dv.Value, "0.0");
            }
            else if (dr.HasValue && Math.Abs(dr.Value) > ResistanceDevLimitMohm)
            {
                kind = RejectKind.ResistanceDeviation;
                reason = "내부저항 편차 " + Signed(dr.Value, "0.00") + " mΩ (기준 ±0.05)";
                shortReason = "저항 편차 " + Signed(dr.Value, "0.00");
            }
            return new StackedCell(m.CellId, time, m.VoltageV, m.ResistanceMohm, dv, dr, kind, reason, shortReason);
        }

        /// <summary>부호 붙은 편차 문자열(+3.0 / -3.0 / 0.0). 반올림 후 0이면 부호 없음.</summary>
        public static string Signed(decimal value, string format)
        {
            decimal digits = format.Length - format.IndexOf('.') - 1;
            decimal rounded = Math.Round(value, (int)digits);
            if (rounded == 0m) return 0m.ToString(format, CultureInfo.InvariantCulture);
            return (rounded > 0m ? "+" : "") + rounded.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
