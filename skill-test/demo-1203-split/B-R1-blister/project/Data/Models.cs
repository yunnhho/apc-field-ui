using System;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시(ZPH_PKG_ORDER_R 출력). 수량 TargetTablets는 정 단위.</summary>
    internal sealed class OrderInfo
    {
        public OrderInfo(string workOrder, string materialCode, string productName, string batch,
            int targetTablets, int tabletsPerBlister, int blistersPerBox, string status)
        {
            WorkOrder = workOrder; MaterialCode = materialCode; ProductName = productName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; Status = status;
        }

        public string WorkOrder { get; private set; }
        public string MaterialCode { get; private set; }
        public string ProductName { get; private set; }
        public string Batch { get; private set; }
        public int TargetTablets { get; private set; }
        public int TabletsPerBlister { get; private set; }
        public int BlistersPerBox { get; private set; }
        /// <summary>STATUS. REL만 시작할 수 있다.</summary>
        public string Status { get; private set; }
    }

    /// <summary>지시 조회 결과: Order가 null이면 Error가 화면에 그대로 나간다.</summary>
    internal sealed class OrderLookup
    {
        public OrderLookup(OrderInfo order, string error) { Order = order; Error = error; }
        public OrderInfo Order { get; private set; }
        public string Error { get; private set; }
    }

    /// <summary>진행 중인 작업(시작된 지시).</summary>
    internal sealed class JobState
    {
        public JobState(OrderInfo order, string workerBadge, DateTime startedAt)
        {
            Order = order; WorkerBadge = workerBadge; StartedAt = startedAt;
        }

        public OrderInfo Order { get; private set; }
        public string WorkerBadge { get; private set; }
        public DateTime StartedAt { get; private set; }
    }

    /// <summary>포장기 카운터(PLC DB10). 단위 블리스터, 속도 블리스터/분.</summary>
    internal sealed class CounterSnapshot
    {
        public CounterSnapshot(int totalPunched, int visionRejects, bool running, int speedPerMinute, int lowSpeedMinutes)
        {
            TotalPunched = totalPunched; VisionRejects = visionRejects; Running = running;
            SpeedPerMinute = speedPerMinute; LowSpeedMinutes = lowSpeedMinutes;
        }

        public int TotalPunched { get; private set; }
        public int VisionRejects { get; private set; }
        public bool Running { get; private set; }
        public int SpeedPerMinute { get; private set; }
        /// <summary>정상 속도의 80 % 미만으로 이어진 분. 소스가 센다.</summary>
        public int LowSpeedMinutes { get; private set; }
    }

    /// <summary>불량 유형별 수량(블리스터). D02 포켓 빈칸은 비전 자동.</summary>
    internal sealed class DefectCounts
    {
        public DefectCounts(int seal, int pocketEmpty, int print, int foilTear)
        {
            Seal = seal; PocketEmpty = pocketEmpty; Print = print; FoilTear = foilTear;
        }

        public int Seal { get; private set; }
        public int PocketEmpty { get; private set; }
        public int Print { get; private set; }
        public int FoilTear { get; private set; }
        public int Total { get { return Seal + PocketEmpty + Print + FoilTear; } }
        public int Manual { get { return Seal + Print + FoilTear; } }
    }

    /// <summary>시간대 한 줄. Start는 작업 시작이 정시가 아니면 첫 줄만 정시가 아니다.</summary>
    internal sealed class HourRow
    {
        public HourRow(DateTime start, DateTime end, int good, DefectCounts defects)
        {
            Start = start; End = end; Good = good; Defects = defects;
        }

        public DateTime Start { get; private set; }
        public DateTime End { get; private set; }
        public int Good { get; private set; }
        public DefectCounts Defects { get; private set; }
    }

    /// <summary>마감 때 SAP 실적 저장(ZPH_PKG_RESULT_S)에 보내는 값.</summary>
    internal sealed class ResultRecord
    {
        public ResultRecord(string workOrder, string batch, int good, DefectCounts defects,
            string worker, string qa, DateTime startedAt, DateTime closedAt)
        {
            WorkOrder = workOrder; Batch = batch; Good = good; Defects = defects;
            Worker = worker; Qa = qa; StartedAt = startedAt; ClosedAt = closedAt;
        }

        public string WorkOrder { get; private set; }
        public string Batch { get; private set; }
        public int Good { get; private set; }
        public DefectCounts Defects { get; private set; }
        public string Worker { get; private set; }
        /// <summary>불량률 한도 이내면 빈 값.</summary>
        public string Qa { get; private set; }
        public DateTime StartedAt { get; private set; }
        public DateTime ClosedAt { get; private set; }
    }
}
