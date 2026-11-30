using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과 (RFC ZPH_PKG_ORDER_R: MATNR, MAKTX, CHARG, TGT_QTY, TAB_PER_BLS, BLS_PER_BOX, STATUS).</summary>
    internal sealed class WorkOrder
    {
        public readonly string Code, ProductCode, ProductName, Batch, Status;
        public readonly int TargetTablets, TabletsPerBlister, BlistersPerBox;

        public WorkOrder(string code, string productCode, string productName, string batch, int targetTablets, int tabletsPerBlister, int blistersPerBox, string status)
        {
            Code = code; ProductCode = productCode; ProductName = productName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; Status = status;
        }

        /// <summary>REL(출고됨)만 시작할 수 있다.</summary>
        public bool CanStart { get { return Status == "REL"; } }
        public int TargetBlisters { get { return TargetTablets / TabletsPerBlister; } }
    }

    /// <summary>진행 중인 작업(시작한 지시 + 시작 작업자 + 시작 시각).</summary>
    internal sealed class RunState
    {
        public readonly WorkOrder Order;
        public readonly string Worker;
        public readonly DateTime StartedAt;

        public RunState(WorkOrder order, string worker, DateTime startedAt) { Order = order; Worker = worker; StartedAt = startedAt; }
    }

    /// <summary>포장기 카운터(PLC S7-1200 DB10): DBD0 총 펀칭, DBX8.0 운전, DBW10 속도. 비전 리젝트(DBD4)는 불량 유형 D02로 합쳐 준다.</summary>
    internal sealed class MachineState
    {
        public readonly int TotalPunched, SpeedPerMin, LowSpeedMinutes;
        public readonly bool Running;

        public MachineState(int totalPunched, bool running, int speedPerMin, int lowSpeedMinutes)
        {
            TotalPunched = totalPunched; Running = running; SpeedPerMin = speedPerMin; LowSpeedMinutes = lowSpeedMinutes;
        }
    }

    /// <summary>시간대 한 줄(정시 기준, 첫 줄은 시작 시각부터). 모든 수량은 블리스터.</summary>
    internal sealed class HourRow
    {
        public readonly string Label;
        public readonly int Good, Defects, PocketBlank, CumulativeGood;

        public HourRow(string label, int good, int defects, int pocketBlank, int cumulativeGood)
        {
            Label = label; Good = good; Defects = defects; PocketBlank = pocketBlank; CumulativeGood = cumulativeGood;
        }

        public int Punched { get { return Good + Defects; } }
    }

    /// <summary>마감 dialog에 넘기는 마감 시점 값.</summary>
    internal sealed class CloseSummary
    {
        public readonly RunState Run;
        public readonly int GoodBlisters, Punched;
        public readonly Dictionary<string, int> Defects;
        public readonly bool MachineRunning;

        public CloseSummary(RunState run, int goodBlisters, int punched, Dictionary<string, int> defects, bool machineRunning)
        {
            Run = run; GoodBlisters = goodBlisters; Punched = punched; MachineRunning = machineRunning;
            Defects = new Dictionary<string, int>(defects);
        }

        public int DefectTotal { get { int n = 0; foreach (int v in Defects.Values) n += v; return n; } }
        public bool OverLimit { get { return PackJudge.IsOverLimit(DefectTotal, Punched); } }
    }

    /// <summary>SAP 실적 저장 RFC ZPH_PKG_RESULT_S 입력: 작업 지시·배치·양품·유형별 불량·작업자·QA·시작/마감 일시.</summary>
    internal sealed class ResultRecord
    {
        public readonly CloseSummary Summary;
        public readonly string Worker, Qa;   // Qa = "" 이면 QA 승인 불필요
        public readonly DateTime ClosedAt;

        public ResultRecord(CloseSummary summary, string worker, string qa, DateTime closedAt)
        {
            Summary = summary; Worker = worker; Qa = qa; ClosedAt = closedAt;
        }
    }

    /// <summary>불량 유형(코드·이름·입력 방식). 비전 자동 유형은 작업자가 입력하지 못한다.</summary>
    internal static class DefectCatalog
    {
        public static readonly string[] Codes = { "D01", "D02", "D03", "D04" };
        public const string PocketBlank = "D02";

        public static string Name(string code)
        {
            switch (code)
            {
                case "D01": return "실링 불량";
                case "D02": return "포켓 빈칸";
                case "D03": return "인쇄 불량";
                default: return "호일 찢김";
            }
        }

        public static bool IsManual(string code) { return code != PocketBlank; }
    }

    /// <summary>사원증 바코드 형식: EMP- + 5자리, QA는 EMP-7로 시작. 작업 지시: WO- + yyMMdd + - + 3자리.</summary>
    internal static class Barcodes
    {
        private static readonly Regex Order = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex Badge = new Regex(@"^EMP-\d{5}$");

        public static bool IsOrder(string code) { return Order.IsMatch(code); }
        public static bool IsQa(string code) { return Badge.IsMatch(code) && code.StartsWith("EMP-7"); }
        public static bool IsWorker(string code) { return Badge.IsMatch(code) && !code.StartsWith("EMP-7"); }
    }
}
