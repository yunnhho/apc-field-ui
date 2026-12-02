using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과. RFC ZPH_PKG_ORDER_R (MATNR/MAKTX/CHARG/TGT_QTY/TAB_PER_BLS/BLS_PER_BOX/STATUS).</summary>
    internal sealed class OrderInfo
    {
        public const string ReleasedStatus = "REL";

        public readonly string WorkOrder, ProductCode, ProductName, Batch, Status;
        public readonly int TargetTablets, TabletsPerBlister, BlistersPerBox;

        public OrderInfo(string workOrder, string productCode, string productName, string batch,
            int targetTablets, int tabletsPerBlister, int blistersPerBox, string status)
        {
            WorkOrder = workOrder; ProductCode = productCode; ProductName = productName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; Status = status;
        }

        public bool IsReleased { get { return Status == ReleasedStatus; } }
    }

    /// <summary>포장기 카운터(PLC S7-1200). DB10.DBD0 / DBD4 / DBX8.0 / DBW10.</summary>
    internal sealed class Counter
    {
        public readonly int TotalPunched, VisionRejects, SpeedPerMinute;
        public readonly bool Running;
        /// <summary>기계 속도가 정상의 80 % 미만으로 이어진 분 수(0 = 해당 없음).</summary>
        public readonly int SlowMinutes;

        public Counter(int totalPunched, int visionRejects, bool running, int speedPerMinute, int slowMinutes)
        {
            TotalPunched = totalPunched; VisionRejects = visionRejects; Running = running;
            SpeedPerMinute = speedPerMinute; SlowMinutes = slowMinutes;
        }
    }

    /// <summary>불량 유형. 비전 자동(D02)은 작업자가 입력하지 않는다.</summary>
    internal sealed class DefectType
    {
        public readonly string Code, Name;
        public readonly bool IsAuto;

        public DefectType(string code, string name, bool isAuto) { Code = code; Name = name; IsAuto = isAuto; }

        public string Label { get { return Code + " " + Name; } }

        public static readonly DefectType Sealing = new DefectType("D01", "실링 불량", false);
        public static readonly DefectType EmptyPocket = new DefectType("D02", "포켓 빈칸", true);
        public static readonly DefectType Print = new DefectType("D03", "인쇄 불량", false);
        public static readonly DefectType FoilTear = new DefectType("D04", "호일 찢김", false);

        public static readonly DefectType[] All = { Sealing, EmptyPocket, Print, FoilTear };
    }

    /// <summary>시간대 한 줄(블리스터 단위). 불량 = 4종 합(포켓 빈칸 포함).</summary>
    internal sealed class HourRow
    {
        public readonly int StartHour, StartMinute, Good, Defect, EmptyPocket;

        public HourRow(int startHour, int startMinute, int good, int defect, int emptyPocket)
        {
            StartHour = startHour; StartMinute = startMinute; Good = good; Defect = defect; EmptyPocket = emptyPocket;
        }

        public string Band { get { return StartHour.ToString("00") + ":" + StartMinute.ToString("00") + "~" + ((StartHour + 1) % 24).ToString("00") + ":00"; } }
        public int Punched { get { return Good + Defect; } }
    }

    /// <summary>화면이 한 번에 읽는 현재 상태. Order == null이면 진행 중 지시 없음.</summary>
    internal sealed class WorkSnapshot
    {
        public readonly OrderInfo Order;
        public readonly string Worker;
        public readonly bool PlcOnline, SapOnline;
        /// <summary>null = 값을 아직 받지 못함(근무 시작 직후, 통신 끊김).</summary>
        public readonly Counter Counter;
        /// <summary>수동 입력 불량 누계, DefectType.All 순서(D02 자리는 0).</summary>
        public readonly int[] ManualDefects;
        /// <summary>최신 시간대가 맨 앞.</summary>
        public readonly IList<HourRow> Hours;
        /// <summary>PLC 값을 마지막으로 받은 시각. 통신이 끊기면 화면의 표가 이 시각의 값임을 밝힌다.</summary>
        public readonly DateTime? LastReceivedAt;

        public WorkSnapshot(OrderInfo order, string worker, bool plcOnline, bool sapOnline, Counter counter,
            int[] manualDefects, IList<HourRow> hours, DateTime? lastReceivedAt = null)
        {
            LastReceivedAt = lastReceivedAt;
            Order = order; Worker = worker; PlcOnline = plcOnline; SapOnline = sapOnline; Counter = counter;
            ManualDefects = manualDefects; Hours = hours;
        }

        public int ManualTotal { get { int t = 0; foreach (int d in ManualDefects) t += d; return t; } }
        public int DefectTotal { get { return (Counter == null ? 0 : Counter.VisionRejects) + ManualTotal; } }
    }

    /// <summary>실적 마감 dialog에 넘기는 읽기 전용 요약.</summary>
    internal sealed class CloseSummary
    {
        public readonly OrderInfo Order;
        public readonly int GoodBlisters, DefectTotal, TotalPunched;
        public readonly bool OverLimit;
        public readonly DateTime StartedAt;

        public CloseSummary(OrderInfo order, int goodBlisters, int defectTotal, int totalPunched, bool overLimit, DateTime startedAt)
        {
            Order = order; GoodBlisters = goodBlisters; DefectTotal = defectTotal; TotalPunched = totalPunched;
            OverLimit = overLimit; StartedAt = startedAt;
        }

        public int GoodTablets { get { return GoodBlisters * Order.TabletsPerBlister; } }
    }

    /// <summary>마감 결과. SAP 실적 저장 RFC ZPH_PKG_RESULT_S 가 3회 재시도 뒤에도 실패하면 Sent = false(미전송).</summary>
    internal sealed class CloseResult
    {
        public readonly bool Sent;
        public CloseResult(bool sent) { Sent = sent; }
    }
}
