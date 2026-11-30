using System.Globalization;

namespace CellMatchStack.Data
{
    internal enum SlotState { Empty, Ok, Reject }

    internal enum RejectKind { None, Duplicate, VoltageRange, ResistanceRange, VoltageDeviation, ResistanceDeviation }

    /// <summary>적층 자리 하나의 결과(불변).</summary>
    internal sealed class StackSlot
    {
        public StackSlot(int number, SlotState state, CellMeasure cell, RejectKind kind, string reason, int voltDevDmv, int resDevCmo)
        {
            Number = number;
            State = state;
            Cell = cell;
            Kind = kind;
            Reason = reason;
            VoltDevDmv = voltDevDmv;
            ResDevCmo = resDevCmo;
        }

        public int Number { get; }
        public SlotState State { get; }
        public CellMeasure Cell { get; }
        public RejectKind Kind { get; }
        /// <summary>거부 사유 문장(OK·빈 자리는 빈 문자열).</summary>
        public string Reason { get; }
        /// <summary>기준 셀 대비 전압 편차, 0.1 mV 단위.</summary>
        public int VoltDevDmv { get; }
        /// <summary>기준 셀 대비 내부저항 편차, 0.01 mΩ 단위.</summary>
        public int ResDevCmo { get; }

        public static StackSlot Empty(int number)
        {
            return new StackSlot(number, SlotState.Empty, null, RejectKind.None, "", 0, 0);
        }
    }

    /// <summary>표시 형식: 전압 0.000 V, 전압 편차 0.0 mV, 내부저항 0.00 mΩ.</summary>
    internal static class Fmt
    {
        public static string Volt(int dmv) { return (dmv / 10000.0).ToString("0.000", CultureInfo.InvariantCulture); }
        public static string VoltDev(int dmv) { return (dmv / 10.0).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture); }
        public static string VoltDevAbs(int dmv) { return (dmv / 10.0).ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Res(int cmo) { return (cmo / 100.0).ToString("0.00", CultureInfo.InvariantCulture); }
        public static string ResDev(int cmo) { return (cmo / 100.0).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// 셀 판정 규칙 한 곳. 경계값은 OK(이상·이하). 절대 범위가 기준 셀 비교보다 먼저다.
    /// </summary>
    internal static class MatchRules
    {
        public const int VoltMinDmv = 36000, VoltMaxDmv = 37000;   // 3.600 ~ 3.700 V
        public const int ResMinCmo = 80, ResMaxCmo = 120;          // 0.80 ~ 1.20 mΩ
        public const int VoltTolDmv = 50;                          // 기준 셀 ±5.0 mV
        public const int ResTolCmo = 5;                            // 기준 셀 ±0.05 mΩ

        /// <param name="reference">기준 셀(첫 번째로 쌓은 셀). 이 셀이 기준 셀 자신이면 null.</param>
        /// <param name="duplicateSlot">같은 셀 ID가 이미 있는 자리 번호(없으면 0).</param>
        public static StackSlot Judge(int number, CellMeasure cell, CellMeasure reference, int duplicateSlot)
        {
            int vDev = reference == null ? 0 : cell.VoltageDmv - reference.VoltageDmv;
            int rDev = reference == null ? 0 : cell.ResistanceCmo - reference.ResistanceCmo;
            RejectKind kind;
            string reason = Check(cell, vDev, rDev, duplicateSlot, out kind);
            return new StackSlot(number, kind == RejectKind.None ? SlotState.Ok : SlotState.Reject, cell, kind, reason, vDev, rDev);
        }

        private static string Check(CellMeasure c, int vDev, int rDev, int dupSlot, out RejectKind kind)
        {
            kind = RejectKind.None;
            if (dupSlot > 0) { kind = RejectKind.Duplicate; return "이미 " + dupSlot + "번 자리에 적층된 셀"; }
            if (c.VoltageDmv > VoltMaxDmv) { kind = RejectKind.VoltageRange; return "전압 상한 초과 " + Fmt.Volt(c.VoltageDmv) + " V (상한 " + Fmt.Volt(VoltMaxDmv) + ")"; }
            if (c.VoltageDmv < VoltMinDmv) { kind = RejectKind.VoltageRange; return "전압 하한 미만 " + Fmt.Volt(c.VoltageDmv) + " V (하한 " + Fmt.Volt(VoltMinDmv) + ")"; }
            if (c.ResistanceCmo > ResMaxCmo) { kind = RejectKind.ResistanceRange; return "내부저항 상한 초과 " + Fmt.Res(c.ResistanceCmo) + " mΩ (상한 " + Fmt.Res(ResMaxCmo) + ")"; }
            if (c.ResistanceCmo < ResMinCmo) { kind = RejectKind.ResistanceRange; return "내부저항 하한 미만 " + Fmt.Res(c.ResistanceCmo) + " mΩ (하한 " + Fmt.Res(ResMinCmo) + ")"; }
            if (System.Math.Abs(vDev) > VoltTolDmv) { kind = RejectKind.VoltageDeviation; return "전압 편차 " + Fmt.VoltDev(vDev) + " mV (허용 ±" + Fmt.VoltDevAbs(VoltTolDmv) + ")"; }
            if (System.Math.Abs(rDev) > ResTolCmo) { kind = RejectKind.ResistanceDeviation; return "내부저항 편차 " + Fmt.ResDev(rDev) + " mΩ (허용 ±" + Fmt.Res(ResTolCmo) + ")"; }
            return "";
        }

        /// <summary>표 판정 칸의 짧은 사유.</summary>
        public static string ShortReason(RejectKind kind)
        {
            switch (kind)
            {
                case RejectKind.Duplicate: return "중복 스캔";
                case RejectKind.VoltageRange: return "전압 범위 밖";
                case RejectKind.ResistanceRange: return "저항 범위 밖";
                case RejectKind.VoltageDeviation: return "전압 편차";
                case RejectKind.ResistanceDeviation: return "저항 편차";
                default: return "";
            }
        }
    }
}
