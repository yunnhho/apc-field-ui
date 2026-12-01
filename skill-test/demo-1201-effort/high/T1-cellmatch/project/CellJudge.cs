using System.Globalization;
using CellMatchStack.Data;

namespace CellMatchStack
{
    /// <summary>셀 판정 결과. 화면 전체(판정판·표·막대·slot·확정 dialog)가 이 값 하나를 따른다.</summary>
    internal sealed class CellVerdict
    {
        public CellVerdict(string summary, string limit, decimal voltageDevMv, decimal resistanceDevMohm, bool voltageNg, bool resistanceNg)
        {
            IsOk = summary.Length == 0;
            Summary = summary;
            Reason = limit.Length == 0 ? summary : summary + " (" + limit + ")";
            VoltageDevMv = voltageDevMv;
            ResistanceDevMohm = resistanceDevMohm;
            VoltageNg = voltageNg;
            ResistanceNg = resistanceNg;
        }

        public bool IsOk { get; private set; }
        /// <summary>거부 사유 요약(표 판정 칸용, OK면 빈 문자열).</summary>
        public string Summary { get; private set; }
        /// <summary>거부 사유 + 기준(판정판용). 예: "전압 편차 +6.0 mV (범위 ±5.0)".</summary>
        public string Reason { get; private set; }
        public decimal VoltageDevMv { get; private set; }
        public decimal ResistanceDevMohm { get; private set; }
        /// <summary>전압(범위 또는 편차) / 내부저항(범위 또는 편차)이 기준 밖 — 표 셀 강조용.</summary>
        public bool VoltageNg { get; private set; }
        public bool ResistanceNg { get; private set; }
    }

    /// <summary>셀 매칭 기준값과 판정 함수(측정 항목마다 한 곳). 경계값은 모두 OK.</summary>
    internal static class CellJudge
    {
        public const int SlotCount = 12;
        public const decimal VoltageMinV = 3.600m, VoltageMaxV = 3.700m;               // 셀 전압 범위(기준과 무관)
        public const decimal ResistanceMinMohm = 0.80m, ResistanceMaxMohm = 1.20m;     // 셀 내부저항 범위(기준과 무관)
        public const decimal VoltageDevLimitMv = 5.0m, ResistanceDevLimitMohm = 0.05m; // 기준 셀 대비 매칭 범위 ±

        /// <summary>reference == null이면 첫 셀(자신이 기준 셀이라 편차 0). 사유가 여럿이면 전압 범위, 저항 범위, 전압 편차, 저항 편차 순으로 첫 번째.</summary>
        public static CellVerdict Judge(CellMeasurement cell, CellMeasurement reference)
        {
            decimal vDev = reference == null ? 0m : (cell.VoltageV - reference.VoltageV) * 1000m;
            decimal rDev = reference == null ? 0m : cell.ResistanceMohm - reference.ResistanceMohm;
            string summary = "", limit = "";
            if (cell.VoltageV > VoltageMaxV) { summary = "전압 상한 초과 " + Volt(cell.VoltageV) + " V"; limit = "상한 " + Volt(VoltageMaxV); }
            else if (cell.VoltageV < VoltageMinV) { summary = "전압 하한 미달 " + Volt(cell.VoltageV) + " V"; limit = "하한 " + Volt(VoltageMinV); }
            else if (cell.ResistanceMohm > ResistanceMaxMohm) { summary = "저항 상한 초과 " + Res(cell.ResistanceMohm) + " mΩ"; limit = "상한 " + Res(ResistanceMaxMohm); }
            else if (cell.ResistanceMohm < ResistanceMinMohm) { summary = "저항 하한 미달 " + Res(cell.ResistanceMohm) + " mΩ"; limit = "하한 " + Res(ResistanceMinMohm); }
            else if (System.Math.Abs(vDev) > VoltageDevLimitMv) { summary = "전압 편차 " + DevMv(vDev) + " mV"; limit = "범위 ±" + DevMv(VoltageDevLimitMv).TrimStart('+'); }
            else if (System.Math.Abs(rDev) > ResistanceDevLimitMohm) { summary = "저항 편차 " + DevRes(rDev) + " mΩ"; limit = "범위 ±" + Res(ResistanceDevLimitMohm); }
            bool vNg = cell.VoltageV > VoltageMaxV || cell.VoltageV < VoltageMinV || System.Math.Abs(vDev) > VoltageDevLimitMv;
            bool rNg = cell.ResistanceMohm > ResistanceMaxMohm || cell.ResistanceMohm < ResistanceMinMohm || System.Math.Abs(rDev) > ResistanceDevLimitMohm;
            return new CellVerdict(summary, limit, vDev, rDev, vNg, rNg);
        }

        public static string Volt(decimal v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
        public static string Res(decimal r) { return r.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string DevMv(decimal mv) { return mv.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture); }
        public static string DevRes(decimal r) { return r.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture); }
    }
}
