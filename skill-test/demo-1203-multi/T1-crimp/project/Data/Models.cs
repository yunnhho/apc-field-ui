using System;

namespace CrimpCellOps.Data
{
    /// <summary>작업 지시(스캔으로 찾는 마스터 정보).</summary>
    internal sealed class WorkOrder
    {
        public WorkOrder(string orderNo, string product, string wireSpec, string terminalPartNo, int targetQty, string applicatorId)
        {
            OrderNo = orderNo;
            Product = product;
            WireSpec = wireSpec;
            TerminalPartNo = terminalPartNo;
            TargetQty = targetQty;
            ApplicatorId = applicatorId;
        }

        public string OrderNo { get; }
        public string Product { get; }
        public string WireSpec { get; }
        public string TerminalPartNo { get; }
        public int TargetQty { get; }
        public string ApplicatorId { get; }
    }

    /// <summary>진행 중 지시의 현재 실적.</summary>
    internal sealed class WorkSnapshot
    {
        public WorkSnapshot(string orderNo, string product, int targetQty, int good, int bad, DateTime startedAt, string applicatorId, int applicatorHits)
        {
            OrderNo = orderNo;
            Product = product;
            TargetQty = targetQty;
            Good = good;
            Bad = bad;
            StartedAt = startedAt;
            ApplicatorId = applicatorId;
            ApplicatorHits = applicatorHits;
        }

        public string OrderNo { get; }
        public string Product { get; }
        public int TargetQty { get; }
        public int Good { get; }
        public int Bad { get; }
        public DateTime StartedAt { get; }
        public string ApplicatorId { get; }
        public int ApplicatorHits { get; }
    }

    /// <summary>압착 높이(C/H) 측정 1건(mm).</summary>
    internal sealed class HeightReading
    {
        public HeightReading(DateTime time, decimal value) { Time = time; Value = value; }
        public DateTime Time { get; }
        public decimal Value { get; }
    }

    /// <summary>시간대별 실적 한 줄(시작 시각 정각 기준).</summary>
    internal sealed class HourlyRow
    {
        public HourlyRow(DateTime hourStart, int good, int bad) { HourStart = hourStart; Good = good; Bad = bad; }
        public DateTime HourStart { get; }
        public int Good { get; }
        public int Bad { get; }
    }

    /// <summary>지난 작업 지시 한 줄.</summary>
    internal sealed class HistoryRow
    {
        public HistoryRow(string orderNo, string product, DateTime startedAt, DateTime endedAt, int good, int bad, string operatorId)
        {
            OrderNo = orderNo;
            Product = product;
            StartedAt = startedAt;
            EndedAt = endedAt;
            Good = good;
            Bad = bad;
            OperatorId = operatorId;
        }

        public string OrderNo { get; }
        public string Product { get; }
        public DateTime StartedAt { get; }
        public DateTime EndedAt { get; }
        public int Good { get; }
        public int Bad { get; }
        public string OperatorId { get; }
    }
}
