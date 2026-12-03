using System;
using System.Collections.Generic;

namespace ShipPalletCheck.Data
{
    /// <summary>출하 지시의 품목 한 줄 (ERP ZSD_SHIP_ORDER_R 품목 표 + 지금까지 스캔한 박스 수).</summary>
    internal sealed class ShipItem
    {
        public ShipItem(string partNo, string name, int orderBoxes, int qtyPerBox, decimal boxKg, int scannedBoxes)
        {
            PartNo = partNo; Name = name; OrderBoxes = orderBoxes; QtyPerBox = qtyPerBox; BoxKg = boxKg; ScannedBoxes = scannedBoxes;
        }
        public string PartNo { get; private set; }
        public string Name { get; private set; }
        public int OrderBoxes { get; private set; }
        public int QtyPerBox { get; private set; }
        public decimal BoxKg { get; private set; }
        public int ScannedBoxes { get; private set; }
        public int RemainingBoxes { get { return Math.Max(0, OrderBoxes - ScannedBoxes); } }
    }

    /// <summary>진행 중인 출하 지시 (KUNNR / NAME1 / DOCK / DUE_TIME + 품목).</summary>
    internal sealed class ShipOrder
    {
        public ShipOrder(string orderNo, string customerCode, string customerName, string dock, DateTime dueTime, IList<ShipItem> items)
        {
            OrderNo = orderNo; CustomerCode = customerCode; CustomerName = customerName; Dock = dock; DueTime = dueTime; Items = items;
        }
        public string OrderNo { get; private set; }
        public string CustomerCode { get; private set; }
        public string CustomerName { get; private set; }
        public string Dock { get; private set; }
        public DateTime DueTime { get; private set; }
        public IList<ShipItem> Items { get; private set; }
        public int OrderBoxes { get { int n = 0; foreach (var i in Items) n += i.OrderBoxes; return n; } }
        public int ScannedBoxes { get { int n = 0; foreach (var i in Items) n += i.ScannedBoxes; return n; } }
    }

    /// <summary>팔레트 한 개. BoxPartNos = 적재 순서대로 박스의 품번(1번 칸부터).</summary>
    internal sealed class PalletInfo
    {
        public PalletInfo(string palletNo, string customerName, bool closed, IList<string> boxPartNos, IDictionary<string, decimal> boxKgByPart,
            IDictionary<string, string> nameByPart, decimal? measuredKg, DateTime? labelTime)
        {
            PalletNo = palletNo; CustomerName = customerName; Closed = closed; BoxPartNos = boxPartNos;
            BoxKgByPart = boxKgByPart; NameByPart = nameByPart; MeasuredKg = measuredKg; LabelTime = labelTime;
        }
        public string PalletNo { get; private set; }
        public string CustomerName { get; private set; }
        public bool Closed { get; private set; }
        public IList<string> BoxPartNos { get; private set; }
        public IDictionary<string, decimal> BoxKgByPart { get; private set; }
        public IDictionary<string, string> NameByPart { get; private set; }
        /// <summary>마감한 팔레트의 마감 때 실측 중량 (열린 팔레트는 null — 저울 값은 ReadScale).</summary>
        public decimal? MeasuredKg { get; private set; }
        public DateTime? LabelTime { get; private set; }
        public int BoxCount { get { return BoxPartNos.Count; } }

        /// <summary>계산 중량 = 박스 중량 합 + 빈 팔레트.</summary>
        public decimal CalcKg
        {
            get { decimal kg = ShipRules.EmptyPalletKg; foreach (var p in BoxPartNos) kg += BoxKgByPart[p]; return kg; }
        }
    }

    /// <summary>팔레트 저울 한 번 읽은 값 (RS-232, 1초마다). UnstableSeconds = 안정 신호가 없는 시간.</summary>
    internal sealed class ScaleReading
    {
        public ScaleReading(decimal kg, bool stable, int unstableSeconds) { Kg = kg; Stable = stable; UnstableSeconds = unstableSeconds; }
        public decimal Kg { get; private set; }
        public bool Stable { get; private set; }
        public int UnstableSeconds { get; private set; }
    }

    /// <summary>스캔 한 건의 처리 결과. Message = 판정판 아래 줄에 그대로 보인다.</summary>
    internal sealed class ScanResult
    {
        public ScanResult(string code, bool accepted, string message) { Code = code; Accepted = accepted; Message = message; }
        public string Code { get; private set; }
        public bool Accepted { get; private set; }
        public string Message { get; private set; }
    }

    /// <summary>스캔 기록 한 줄 (최근 스캔 표).</summary>
    internal sealed class ScanLogRow
    {
        public ScanLogRow(DateTime at, string code, string partNo, string palletNo, bool accepted, string content)
        {
            At = at; Code = code; PartNo = partNo; PalletNo = palletNo; Accepted = accepted; Content = content;
        }
        public DateTime At { get; private set; }
        public string Code { get; private set; }
        public string PartNo { get; private set; }
        public string PalletNo { get; private set; }
        public bool Accepted { get; private set; }
        public string Content { get; private set; }
    }

    /// <summary>실행한 동작의 결과 (팔레트 마감·출하 마감·재전송·재발행).</summary>
    internal sealed class ActionResult
    {
        public ActionResult(bool ok, string message, bool applied = false) { Ok = ok; Message = message; Applied = applied || ok; }
        public bool Ok { get; private set; }
        /// <summary>동작은 적용됐는지(Ok=false여도 true일 수 있다: 팔레트는 마감됐지만 프린터 오류).</summary>
        public bool Applied { get; private set; }
        public string Message { get; private set; }
    }

    /// <summary>출하 마감 dialog가 읽기 전용으로 보여 줄 값. OpenPalletNo = 아직 마감 안 된 팔레트(없으면 null).</summary>
    internal sealed class ShipCloseInfo
    {
        public ShipCloseInfo(ShipOrder order, int palletCount, string openPalletNo, DateTime now)
        {
            Order = order; PalletCount = palletCount; OpenPalletNo = openPalletNo; Now = now;
        }
        public ShipOrder Order { get; private set; }
        public int PalletCount { get; private set; }
        public string OpenPalletNo { get; private set; }
        public DateTime Now { get; private set; }
    }

    /// <summary>출하 이력 한 줄 (출하 지시 단위).</summary>
    internal sealed class ShipHistoryRow
    {
        public ShipHistoryRow(string orderNo, string customerName, string dock, int palletCount, int boxCount, DateTime closedAt, string worker, bool sent)
        {
            OrderNo = orderNo; CustomerName = customerName; Dock = dock; PalletCount = palletCount; BoxCount = boxCount;
            ClosedAt = closedAt; Worker = worker; Sent = sent;
        }
        public string OrderNo { get; private set; }
        public string CustomerName { get; private set; }
        public string Dock { get; private set; }
        public int PalletCount { get; private set; }
        public int BoxCount { get; private set; }
        public DateTime ClosedAt { get; private set; }
        public string Worker { get; private set; }
        public bool Sent { get; private set; }
    }

    /// <summary>선택한 출하 지시의 팔레트 한 줄 (이력).</summary>
    internal sealed class PalletHistoryRow
    {
        public PalletHistoryRow(string palletNo, int boxCount, decimal measuredKg, DateTime labelTime)
        {
            PalletNo = palletNo; BoxCount = boxCount; MeasuredKg = measuredKg; LabelTime = labelTime;
        }
        public string PalletNo { get; private set; }
        public int BoxCount { get; private set; }
        public decimal MeasuredKg { get; private set; }
        public DateTime LabelTime { get; private set; }
    }
}
