using System;
using System.Globalization;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과 (RFC ZPH_PKG_ORDER_R 출력 필드).</summary>
    internal sealed class OrderInfo
    {
        public const string ReleasedStatus = "REL";   // STATUS: REL(출고됨)만 시작 가능

        public OrderInfo(string workOrder, string materialCode, string productName, string batch,
            int targetTablets, int tabletsPerBlister, int blistersPerBox, string status)
        {
            WorkOrder = workOrder; MaterialCode = materialCode; ProductName = productName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; Status = status;
        }

        public string WorkOrder { get; private set; }
        public string MaterialCode { get; private set; }   // MATNR
        public string ProductName { get; private set; }    // MAKTX
        public string Batch { get; private set; }          // CHARG
        public int TargetTablets { get; private set; }     // TGT_QTY (정)
        public int TabletsPerBlister { get; private set; } // TAB_PER_BLS
        public int BlistersPerBox { get; private set; }    // BLS_PER_BOX
        public string Status { get; private set; }         // STATUS
        public bool IsReleased { get { return Status == ReleasedStatus; } }
        public int TargetBlisters { get { return TargetTablets / TabletsPerBlister; } }
    }

    /// <summary>진행 중인 작업(시작 시 작업자 사원증 스캔).</summary>
    internal sealed class JobInfo
    {
        public JobInfo(OrderInfo order, string operatorId, DateTime startedAt) { Order = order; OperatorId = operatorId; StartedAt = startedAt; }
        public OrderInfo Order { get; private set; }
        public string OperatorId { get; private set; }
        public DateTime StartedAt { get; private set; }
    }

    /// <summary>포장기 카운터(PLC S7-1200). 주소는 PlcAddress 상수.</summary>
    internal sealed class CounterInfo
    {
        public const string PlcTotalPunch = "DB10.DBD0", PlcVisionReject = "DB10.DBD4", PlcRunning = "DB10.DBX8.0", PlcSpeed = "DB10.DBW10";

        public CounterInfo(int totalPunch, int visionReject, bool running, int speedBpm, int lowSpeedMinutes)
        {
            TotalPunch = totalPunch; VisionReject = visionReject; Running = running; SpeedBpm = speedBpm; LowSpeedMinutes = lowSpeedMinutes;
        }

        public int TotalPunch { get; private set; }       // 블리스터
        public int VisionReject { get; private set; }     // 블리스터 (포켓 빈칸 자동)
        public bool Running { get; private set; }
        public int SpeedBpm { get; private set; }         // 블리스터/분
        public int LowSpeedMinutes { get; private set; }  // 정상의 80 % 미만으로 이어진 분
    }

    /// <summary>한 시간대의 실적(블리스터). 불량은 4종 각각.</summary>
    internal sealed class SlotInfo
    {
        public SlotInfo(string label, int good, int sealing, int pocketBlank, int printing, int foilTear)
        {
            Label = label; Good = good; Sealing = sealing; PocketBlank = pocketBlank; Printing = printing; FoilTear = foilTear;
        }

        public string Label { get; private set; }
        public int Good { get; private set; }
        public int Sealing { get; private set; }      // D01
        public int PocketBlank { get; private set; }  // D02 (비전 자동)
        public int Printing { get; private set; }     // D03
        public int FoilTear { get; private set; }     // D04
        public int Defects { get { return Sealing + PocketBlank + Printing + FoilTear; } }
        public int Punch { get { return Good + Defects; } }

        /// <summary>수동 불량 입력(음수 = 정정)을 반영한 새 시간대. 총 펀칭 수는 그대로, 양품이 그만큼 줄거나 는다.</summary>
        public SlotInfo WithManualDefect(string code, int qty)
        {
            return new SlotInfo(Label, Good - qty,
                Sealing + (code == DefectTypes.Sealing ? qty : 0), PocketBlank,
                Printing + (code == DefectTypes.Printing ? qty : 0), FoilTear + (code == DefectTypes.FoilTear ? qty : 0));
        }
    }

    internal sealed class DefectCount
    {
        public DefectCount(string code, string name, bool isAuto, int qty) { Code = code; Name = name; IsAuto = isAuto; Qty = qty; }
        public string Code { get; private set; }
        public string Name { get; private set; }
        public bool IsAuto { get; private set; }
        public int Qty { get; private set; }
    }

    internal static class DefectTypes
    {
        public const string Sealing = "D01", PocketBlank = "D02", Printing = "D03", FoilTear = "D04";
    }

    /// <summary>불량률·속도 판정 한 곳. 한도는 상수로 여기에만 둔다(화면·마감 dialog가 같은 함수를 쓴다).</summary>
    internal static class ProductionStats
    {
        public const decimal RateLimitPct = 0.5m;       // 불량률 한도 %: 같으면 정상, 초과면 경고
        public const int NormalSpeed = 240;             // 정상 속도 블리스터/분
        public const decimal LowSpeedRatio = 0.8m;      // 정상의 80 % 미만
        public const int LowSpeedWarnMinutes = 10;      // 이 시간 이상 이어지면 경고
        public const string QaPrefix = "EMP-7";         // QA 사원증
        public const string BadgePrefix = "EMP-";
        public const string OrderPrefix = "WO-";

        public static decimal RatePct(int defects, int punch) { return punch <= 0 ? 0m : defects * 100m / punch; }

        /// <summary>반올림 전 값으로 비교한다(0.5와 같으면 정상).</summary>
        public static bool RateOver(int defects, int punch) { return RatePct(defects, punch) > RateLimitPct; }

        public static bool SpeedLow(CounterInfo c)
        {
            return c.Running && c.SpeedBpm < NormalSpeed * LowSpeedRatio && c.LowSpeedMinutes >= LowSpeedWarnMinutes;
        }

        public static bool IsQaBadge(string code) { return code.StartsWith(QaPrefix, StringComparison.OrdinalIgnoreCase); }
        public static bool IsOperatorBadge(string code) { return code.StartsWith(BadgePrefix, StringComparison.OrdinalIgnoreCase) && !IsQaBadge(code); }

        public static string Pct(decimal value) { return value.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string Qty(int value) { return value.ToString("#,0", CultureInfo.InvariantCulture); }
    }

    /// <summary>마감 dialog에 보여 줄 읽기 전용 실적 요약.</summary>
    internal sealed class CloseSummary
    {
        public CloseSummary(OrderInfo order, int goodBlisters, int defects, int punch, bool running)
        {
            Order = order; GoodBlisters = goodBlisters; Defects = defects; Punch = punch; Running = running;
        }

        public OrderInfo Order { get; private set; }
        public int GoodBlisters { get; private set; }
        public int Defects { get; private set; }
        public int Punch { get; private set; }
        public bool Running { get; private set; }
        public int GoodTablets { get { return GoodBlisters * Order.TabletsPerBlister; } }
        public decimal RatePct { get { return ProductionStats.RatePct(Defects, Punch); } }
        public bool RateOver { get { return ProductionStats.RateOver(Defects, Punch); } }
        public static CloseSummary From(IMainViewSource source)
        {
            var counter = source.GetCounter();
            int defects = source.GetDefects().Sum(d => d.Qty);
            return new CloseSummary(source.GetJob().Order, counter.TotalPunch - defects, defects, counter.TotalPunch, counter.Running);
        }

        public decimal AchievementPct { get { return GoodTablets * 100m / Order.TargetTablets; } }
    }
}
