using System;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    // 데이터 모양(읽기 전용 값 객체). 실제 연결 때 MES REST·PLC 응답을 이 모양으로 바꿔 채운다.

    /// <summary>MES 작업지시 (GET /wo?line=CAL-2&amp;date=).</summary>
    internal sealed class WorkOrderInfo
    {
        public readonly string No, PartNo, PartName, StateWord;
        public readonly int Qty, Good;
        public readonly DateTime Due;
        public readonly StatusKind State;
        public readonly string Transmit;   // "", "전송됨", "미전송"

        public WorkOrderInfo(string no, string partNo, string partName, int qty, int good, DateTime due, StatusKind state, string stateWord, string transmit)
        {
            No = no; PartNo = partNo; PartName = partName; Qty = qty; Good = good; Due = due; State = state; StateWord = stateWord; Transmit = transmit;
        }
    }

    /// <summary>BOM 한 줄: 자재 코드·이름·제품 1개당 소요 개수.</summary>
    internal sealed class BomItem
    {
        public readonly string Code, Name;
        public readonly int PerUnit;
        public BomItem(string code, string name, int perUnit) { Code = code; Name = name; PerUnit = perUnit; }
    }

    /// <summary>자재 한 종의 현재 투입 LOT.</summary>
    internal sealed class LotState
    {
        public readonly string Code, Name, Lot;
        public readonly int Remaining;
        public readonly DateTime LoadedAt, Expires;
        public LotState(string code, string name, string lot, int remaining, DateTime loadedAt, DateTime expires)
        {
            Code = code; Name = name; Lot = lot; Remaining = remaining; LoadedAt = loadedAt; Expires = expires;
        }
    }

    /// <summary>자재 LOT 스캔 이력 한 줄(승인·거부).</summary>
    internal sealed class LotEvent
    {
        public readonly DateTime At;
        public readonly string Scan, Material, Result, Reason;
        public readonly StatusKind Status;
        public LotEvent(DateTime at, string scan, string material, StatusKind status, string result, string reason)
        {
            At = at; Scan = scan; Material = material; Status = status; Result = result; Reason = reason;
        }
    }

    /// <summary>OP10·OP20 결과 한 줄. 해당 공정이 아닌 측정값은 NaN(표에 빈 칸).</summary>
    internal sealed class AssemblyRow
    {
        public readonly string Serial, Op;
        public readonly DateTime At;
        public readonly double Force, Depth, Torque1, Torque2;
        public readonly int Angle1, Angle2;
        public AssemblyRow(string serial, string op, DateTime at, double force, double depth, double torque1, int angle1, double torque2, int angle2)
        {
            Serial = serial; Op = op; At = at; Force = force; Depth = depth; Torque1 = torque1; Angle1 = angle1; Torque2 = torque2; Angle2 = angle2;
        }
    }

    /// <summary>OP30 누설 시험 결과 한 줄.</summary>
    internal sealed class LeakRow
    {
        public readonly string Serial;
        public readonly DateTime At;
        public readonly double Leak, Pressure;
        public LeakRow(string serial, DateTime at, double leak, double pressure) { Serial = serial; At = at; Leak = leak; Pressure = pressure; }
    }

    /// <summary>불량 한 건. Disposition: "" = 미처리.</summary>
    internal sealed class DefectRow
    {
        public readonly string Serial, Op, Item, Value, DefectType, Disposition;
        public readonly DateTime At;
        public DefectRow(string serial, string op, string item, string value, DateTime at, string defectType, string disposition)
        {
            Serial = serial; Op = op; Item = item; Value = value; At = at; DefectType = defectType; Disposition = disposition;
        }
    }

    /// <summary>현재 포장 박스.</summary>
    internal sealed class PackBox
    {
        public readonly string No;
        public readonly string[] Serials;   // 채운 칸 순서대로
        public PackBox(string no, string[] serials) { No = no; Serials = serials; }
    }

    /// <summary>설비 상태·알람.</summary>
    internal sealed class EquipmentRow
    {
        public readonly string Name, StateWord;
        public readonly StatusKind Status;
        public EquipmentRow(string name, StatusKind status, string stateWord) { Name = name; Status = status; StateWord = stateWord; }
    }

    internal sealed class AlarmRow
    {
        public readonly DateTime At;
        public readonly string Equipment, Text;
        public readonly StatusKind Status;
        public AlarmRow(DateTime at, string equipment, StatusKind status, string text) { At = at; Equipment = equipment; Status = status; Text = text; }
    }

    /// <summary>제품 이력 조회 한 줄(시리얼 목록).</summary>
    internal sealed class SerialSummary
    {
        public readonly string Serial, Box, Verdict;
        public readonly StatusKind Status;
        public readonly DateTime At;
        public SerialSummary(string serial, DateTime at, StatusKind status, string verdict, string box)
        {
            Serial = serial; At = at; Status = status; Verdict = verdict; Box = box;
        }
    }

    /// <summary>제어·막힘 판단 결과: 막히면 이유 글.</summary>
    internal sealed class Gate
    {
        public readonly bool Allowed;
        public readonly string Reason;
        private Gate(bool allowed, string reason) { Allowed = allowed; Reason = reason; }
        public static Gate Open() { return new Gate(true, ""); }
        public static Gate Block(string reason) { return new Gate(false, reason); }
    }

    /// <summary>오늘 집계. 작업지시 진행 카드·공정 화면 집계의 단일 출처.</summary>
    internal sealed class DayCounts
    {
        public readonly int Started, Op10Ok, Op10Ng, Op20Ok, Op20Ng, Op30Ok, Op30Ng, Packed, Scrapped, ThisHour;
        public DayCounts(int started, int op10Ok, int op10Ng, int op20Ok, int op20Ng, int op30Ok, int op30Ng, int packed, int scrapped, int thisHour)
        {
            Started = started; Op10Ok = op10Ok; Op10Ng = op10Ng; Op20Ok = op20Ok; Op20Ng = op20Ng;
            Op30Ok = op30Ok; Op30Ng = op30Ng; Packed = packed; Scrapped = scrapped; ThisHour = thisHour;
        }
        public int Defects { get { return Op10Ng + Op20Ng + Op30Ng; } }
    }
}
