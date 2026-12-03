using System;

namespace CaliperMES.Data
{
    // 데이터 모양: MES / PLC / 시험기가 주는 값. 읽기 전용(readonly 필드 + 생성자).

    /// <summary>MES 작업지시. 조회 API: GET /wo?line=CAL-2&amp;date=</summary>
    internal sealed class WorkOrderRow
    {
        public readonly string Id, PartNo, PartName, State, Transmit;
        public readonly int Qty;
        public readonly DateTime Due;

        /// <param name="state">"대기" / "진행" / "마감"</param>
        /// <param name="transmit">마감된 지시의 실적 전송: "전송됨" / "미전송", 그 외 ""</param>
        public WorkOrderRow(string id, string partNo, string partName, int qty, DateTime due, string state, string transmit)
        {
            Id = id; PartNo = partNo; PartName = partName; Qty = qty; Due = due; State = state; Transmit = transmit;
        }
    }

    /// <summary>BOM 한 줄과 현재 투입 LOT. Lot이 ""이면 아직 투입 안 됨.</summary>
    internal sealed class BomLine
    {
        public readonly string Code, Name, Lot;
        public readonly int PerUnit, Remaining;
        public readonly DateTime LoadedAt, ExpiryDate;   // ExpiryDate: MES가 LOT 라벨 정보로 주는 유효기간

        public BomLine(string code, string name, int perUnit, string lot, int remaining, DateTime loadedAt, DateTime expiryDate)
        {
            Code = code; Name = name; PerUnit = perUnit; Lot = lot; Remaining = remaining; LoadedAt = loadedAt; ExpiryDate = expiryDate;
        }
    }

    /// <summary>진행 중 작업지시의 진행 수치.</summary>
    internal sealed class OrderProgress
    {
        public readonly int Started, Op10Ok, Op20Ok, Good, Ng, Discarded, Packed, HourDone, Op10Ng, Op20Ng, Op30Ng, LeakInvalid;
        public readonly string OpenBox;       // 열린 포장 박스 번호, 없으면 ""
        public readonly int OpenDefects;      // 미처리 불량 건수

        public OrderProgress(int started, int op10Ok, int op20Ok, int good, int ng, int discarded, int packed, int hourDone,
            int op10Ng, int op20Ng, int op30Ng, int invalid, string openBox, int openDefects)
        {
            Started = started; Op10Ok = op10Ok; Op20Ok = op20Ok; Good = good; Ng = ng; Discarded = discarded; Packed = packed;
            HourDone = hourDone; Op10Ng = op10Ng; Op20Ng = op20Ng; Op30Ng = op30Ng; LeakInvalid = invalid;
            OpenBox = openBox; OpenDefects = openDefects;
        }
    }

    /// <summary>자재 투입·교체·반납 이력 한 줄.</summary>
    internal sealed class MaterialEvent
    {
        public readonly DateTime At;
        public readonly string Material, Lot, Kind;

        public MaterialEvent(DateTime at, string material, string lot, string kind) { At = at; Material = material; Lot = lot; Kind = kind; }
    }

    /// <summary>OP10(압입) + OP20(체결) 결과, 설비(PLC)에서 자동으로 들어온다. 아직 안 한 공정 값은 NaN.</summary>
    internal sealed class AssemblyRecord
    {
        public readonly string Serial;
        public readonly DateTime At;
        public readonly double Force, Depth, Torque1, Torque2;
        public readonly int Angle1, Angle2;

        public AssemblyRecord(string serial, DateTime at, double force, double depth, double torque1, int angle1, double torque2, int angle2)
        {
            Serial = serial; At = at; Force = force; Depth = depth; Torque1 = torque1; Angle1 = angle1; Torque2 = torque2; Angle2 = angle2;
        }
    }

    /// <summary>OP30 누설 시험 결과(시험기). Attempt = 같은 시리얼의 시험 횟수.</summary>
    internal sealed class LeakRecord
    {
        public readonly string Serial;
        public readonly DateTime At;
        public readonly double Leak, Pressure;
        public readonly int Attempt;

        public LeakRecord(string serial, DateTime at, double leak, double pressure, int attempt)
        {
            Serial = serial; At = at; Leak = leak; Pressure = pressure; Attempt = attempt;
        }
    }

    /// <summary>불량 한 건. Disposition이 ""이면 미처리 불량.</summary>
    internal sealed class DefectRecord
    {
        public readonly string Serial, Process, Item, Value, Disposition, WorkOrder;
        public readonly DateTime At;

        public DefectRecord(string serial, string process, string item, string value, DateTime at, string disposition, string workOrder = "")
        {
            Serial = serial; Process = process; Item = item; Value = value; At = at; Disposition = disposition; WorkOrder = workOrder;
        }

        public DefectRecord WithOrder(string workOrder)
        {
            return new DefectRecord(Serial, Process, Item, Value, At, Disposition, workOrder);
        }
    }

    /// <summary>작업지시에 투입된 자재 LOT 한 줄과 사용 수량(이전 LOT 포함).</summary>
    internal sealed class LotUsageRow
    {
        public readonly string Material, Lot;
        public readonly int Used;

        public LotUsageRow(string material, string lot, int used) { Material = material; Lot = lot; Used = used; }
    }

    /// <summary>현재 열린 포장 박스와 담긴 시리얼(앞 칸부터).</summary>
    internal sealed class BoxState
    {
        public readonly string BoxNo;
        public readonly string[] Serials;

        public BoxState(string boxNo, string[] serials) { BoxNo = boxNo; Serials = serials; }
    }

    /// <summary>제품 시리얼 하나의 이력 상세(제품 이력 조회).</summary>
    internal sealed class SerialDetail
    {
        public readonly string Serial, WorkOrder, Box, Rework;
        public readonly string[][] Processes;   // 공정, 시각, 결과, 내용
        public readonly string[][] Materials;   // 자재, LOT

        public SerialDetail(string serial, string workOrder, string box, string rework, string[][] processes, string[][] materials)
        {
            Serial = serial; WorkOrder = workOrder; Box = box; Rework = rework; Processes = processes; Materials = materials;
        }
    }
}
