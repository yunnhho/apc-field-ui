using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과(RFC ZPH_PKG_ORDER_R 출력). 수량은 블리스터 단위로 관리한다.</summary>
    internal sealed class WorkOrder
    {
        public readonly string OrderNo, Matnr, Maktx, Charg, Status;
        public readonly int TargetTablets, TabletsPerBlister, BlistersPerBox;

        public WorkOrder(string orderNo, string matnr, string maktx, string charg, int targetTablets, int tabletsPerBlister, int blistersPerBox, string status)
        {
            OrderNo = orderNo; Matnr = matnr; Maktx = maktx; Charg = charg; Status = status;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox;
        }

        public int TargetBlisters { get { return TargetTablets / TabletsPerBlister; } }
    }

    /// <summary>진행 중인 작업(지시 + 시작한 작업자).</summary>
    internal sealed class WorkSession
    {
        public readonly WorkOrder Order;
        public readonly string OperatorBadge, StartedAt;

        public WorkSession(WorkOrder order, string operatorBadge, string startedAt)
        {
            Order = order; OperatorBadge = operatorBadge; StartedAt = startedAt;
        }
    }

    /// <summary>포장기 카운터 중 화면이 쓰는 값(PLC DB10.DBX8.0 운전 상태, DB10.DBW10 속도).</summary>
    internal sealed class MachineStatus
    {
        public readonly bool Running;
        public readonly int SpeedPerMinute, SlowMinutes;   // SlowMinutes = 정상의 80 % 미만으로 이어진 분

        public MachineStatus(bool running, int speedPerMinute, int slowMinutes)
        {
            Running = running; SpeedPerMinute = speedPerMinute; SlowMinutes = slowMinutes;
        }
    }

    /// <summary>작업 시작부터의 합계(블리스터). 불량 유형별 수량은 DefectCodes 순서(D01..D04).</summary>
    internal sealed class ProductionTotals
    {
        public readonly int Punched;                 // 총 펀칭 수(DB10.DBD0)
        private readonly int[] _defects;

        public ProductionTotals(int punched, int[] defectsByCode)
        {
            Punched = punched; _defects = (int[])defectsByCode.Clone();
        }

        public int Defect(string code) { return _defects[DefectCodes.IndexOf(code)]; }
        public int DefectTotal { get { int sum = 0; foreach (int d in _defects) sum += d; return sum; } }
        public int Good { get { return Punched - DefectTotal; } }
    }

    /// <summary>시간대 한 줄. PocketBlank = 그 시간대의 포켓 빈칸(D02) 수.</summary>
    internal sealed class HourRow
    {
        public readonly string Label;
        public readonly int Good, Defect, PocketBlank, CumulativeGood;

        public HourRow(string label, int good, int defect, int pocketBlank, int cumulativeGood)
        {
            Label = label; Good = good; Defect = defect; PocketBlank = pocketBlank; CumulativeGood = cumulativeGood;
        }

        public int Punched { get { return Good + Defect; } }
    }

    /// <summary>불량 유형 코드(요구사항서 6절).</summary>
    internal static class DefectCodes
    {
        public static readonly string[] All = { "D01", "D02", "D03", "D04" };
        public static readonly string[] Names = { "실링 불량", "포켓 빈칸", "인쇄 불량", "호일 찢김" };
        public const string PocketBlank = "D02";   // 비전 자동 집계, 작업자 입력 아님

        public static int IndexOf(string code) { return new List<string>(All).IndexOf(code); }
        public static string NameOf(string code) { return Names[IndexOf(code)]; }
    }
}
