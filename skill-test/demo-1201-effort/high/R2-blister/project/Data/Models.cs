using System;
using System.Collections.Generic;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP ZPH_PKG_ORDER_R 출력(MATNR, MAKTX, CHARG, TGT_QTY, TAB_PER_BLS, BLS_PER_BOX, STATUS).</summary>
    internal sealed class WorkOrder
    {
        public const string ReleasedStatus = "REL";

        public WorkOrder(string orderNo, string productCode, string productName, string batch,
            int targetBlisters, int tabletsPerBlister, int blistersPerBox, string status)
        {
            OrderNo = orderNo; ProductCode = productCode; ProductName = productName; Batch = batch;
            TargetBlisters = targetBlisters; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; Status = status;
        }

        public string OrderNo { get; }
        public string ProductCode { get; }      // MATNR
        public string ProductName { get; }      // MAKTX
        public string Batch { get; }            // CHARG
        public int TargetBlisters { get; }      // TGT_QTY를 블리스터 수로 본다(질문 1)
        public int TabletsPerBlister { get; }   // TAB_PER_BLS
        public int BlistersPerBox { get; }      // BLS_PER_BOX
        public string Status { get; }           // STATUS: REL만 시작 가능
        public bool IsReleased { get { return Status == ReleasedStatus; } }
    }

    /// <summary>진행 중인 작업(지시 + 작업자 + 시작 시각).</summary>
    internal sealed class WorkSession
    {
        public WorkSession(WorkOrder order, string workerId, DateTime startedAt)
        {
            Order = order; WorkerId = workerId; StartedAt = startedAt;
        }

        public WorkOrder Order { get; }
        public string WorkerId { get; }
        public DateTime StartedAt { get; }
    }

    /// <summary>시간대 한 줄(1시간 단위, 정시 기준). 수량은 블리스터. 불량 4종: D01 실링 · D02 포켓 빈칸(비전) · D03 인쇄 · D04 호일 찢김.</summary>
    internal sealed class HourRow
    {
        public HourRow(DateTime from, DateTime to, int punches, int sealing, int pocketEmpty, int print, int tear)
        {
            From = from; To = to; Punches = punches; Sealing = sealing; PocketEmpty = pocketEmpty; Print = print; Tear = tear;
        }

        public DateTime From { get; }
        public DateTime To { get; }
        public int Punches { get; }
        public int Sealing { get; }
        public int PocketEmpty { get; }
        public int Print { get; }
        public int Tear { get; }
        public int Defects { get { return Sealing + PocketEmpty + Print + Tear; } }
        public int Good { get { return Punches - Defects; } }

        /// <summary>수동 입력(음수 = 정정)을 반영한 새 행. 포켓 빈칸(D02)은 비전 자동이라 받지 않는다.</summary>
        public HourRow Add(string code, int quantity)
        {
            switch (code)
            {
                case "D01": return new HourRow(From, To, Punches, Sealing + quantity, PocketEmpty, Print, Tear);
                case "D03": return new HourRow(From, To, Punches, Sealing, PocketEmpty, Print + quantity, Tear);
                case "D04": return new HourRow(From, To, Punches, Sealing, PocketEmpty, Print, Tear + quantity);
                default: throw new ArgumentException("수동 입력 불량 유형이 아닙니다: " + code);
            }
        }
    }

    /// <summary>
    /// 한 번 읽은 생산 현황. 합계는 시간대 행의 합이다.
    /// PLC DB10: DBD0 총 펀칭 수 · DBD4 비전 리젝트 수 · DBX8.0 운전 상태 · DBW10 기계 속도. LowSpeedMinutes는 데이터 쪽이 센다.
    /// </summary>
    internal sealed class ProductionSnapshot
    {
        public ProductionSnapshot(IList<HourRow> hourly, bool running, int speed, int lowSpeedMinutes)
        {
            Hourly = hourly; Running = running; Speed = speed; LowSpeedMinutes = lowSpeedMinutes;
        }

        public IList<HourRow> Hourly { get; }       // 시간 순서(오래된 것이 앞)
        public bool Running { get; }
        public int Speed { get; }                   // 블리스터/분
        public int LowSpeedMinutes { get; }         // 정상의 80 % 미만으로 이어진 분(아니면 0)
        public int Punches { get { return Hourly.Sum(r => r.Punches); } }
        public int Sealing { get { return Hourly.Sum(r => r.Sealing); } }
        public int PocketEmpty { get { return Hourly.Sum(r => r.PocketEmpty); } }
        public int Print { get { return Hourly.Sum(r => r.Print); } }
        public int Tear { get { return Hourly.Sum(r => r.Tear); } }
        public int Defects { get { return Sealing + PocketEmpty + Print + Tear; } }
        public int Good { get { return Punches - Defects; } }
    }

    /// <summary>SAP 실적 저장 ZPH_PKG_RESULT_S 입력(작업 지시, 배치, 양품, 불량 유형별 수량, 작업자, QA, 시작·마감 일시).</summary>
    internal sealed class ClosingRecord
    {
        public ClosingRecord(WorkOrder order, ProductionSnapshot totals, string workerId, string qaId, DateTime startedAt, DateTime closedAt)
        {
            OrderNo = order.OrderNo; Batch = order.Batch; Good = totals.Good;
            Sealing = totals.Sealing; PocketEmpty = totals.PocketEmpty; Print = totals.Print; Tear = totals.Tear;
            WorkerId = workerId; QaId = qaId; StartedAt = startedAt; ClosedAt = closedAt;
        }

        public string OrderNo { get; }
        public string Batch { get; }
        public int Good { get; }
        public int Sealing { get; }
        public int PocketEmpty { get; }
        public int Print { get; }
        public int Tear { get; }
        public string WorkerId { get; }
        public string QaId { get; }             // 불량률 한도 이내면 빈 문자열
        public DateTime StartedAt { get; }
        public DateTime ClosedAt { get; }
    }
}
