using System;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    /// <summary>MES 작업지시 (GET /wo?line=CAL-2&amp;date=). Status: 대기 / 진행 / 마감. Sent: 마감 건의 실적 전송 상태(전송됨 / 미전송), 그 외 빈 값.</summary>
    internal sealed class WorkOrderInfo
    {
        public readonly string No, Part, Name, Due, Status, Sent;
        public readonly int Qty;

        public WorkOrderInfo(string no, string part, string name, int qty, string due, string status, string sent)
        {
            No = no; Part = part; Name = name; Qty = qty; Due = due; Status = status; Sent = sent;
        }
    }

    /// <summary>BOM 한 줄과 현재 투입 LOT. Lot 빈 값 = 미투입.</summary>
    internal sealed class BomLine
    {
        public readonly string Material, Code, Lot;
        public readonly int PerUnit, Remain;
        public readonly DateTime? LoadedAt, Expiry;

        public BomLine(string material, string code, int perUnit, string lot, int remain, DateTime? loadedAt, DateTime? expiry)
        {
            Material = material; Code = code; PerUnit = perUnit; Lot = lot; Remain = remain; LoadedAt = loadedAt; Expiry = expiry;
        }
    }

    /// <summary>진행 중 작업지시의 진행 수량.</summary>
    internal sealed class WorkProgress
    {
        public readonly int Ordered, Loaded, Op10Done, Op20Done, Good, Defect, Packed;

        public WorkProgress(int ordered, int loaded, int op10Done, int op20Done, int good, int defect, int packed)
        {
            Ordered = ordered; Loaded = loaded; Op10Done = op10Done; Op20Done = op20Done; Good = good; Defect = defect; Packed = packed;
        }
    }

    /// <summary>OP10(압입)·OP20(체결) 결과 한 건. 값은 설비(PLC)에서 자동으로 온다. Reason: NG 사유(OK이면 빈 값).</summary>
    internal sealed class AssemblyResult
    {
        public readonly string Serial, Reason;
        public readonly DateTime Time;
        public readonly double Force, Depth, Torque1, Torque2;
        public readonly int Angle1, Angle2;

        public AssemblyResult(string serial, DateTime time, double force, double depth, double torque1, int angle1, double torque2, int angle2)
        {
            Serial = serial; Time = time; Force = force; Depth = depth; Torque1 = torque1; Angle1 = angle1; Torque2 = torque2; Angle2 = angle2;
            Reason = Judge();
        }

        public bool Ok { get { return Reason.Length == 0; } }

        /// <summary>표 판정 칸용 짧은 사유: 값은 같은 행의 열에 있어 "OP20 토크 B2 상한 초과"까지만.</summary>
        public string Brief
        {
            get
            {
                foreach (string key in new[] { " 상한 초과", " 하한 미달", " 범위 밖" })
                {
                    int i = Reason.IndexOf(key, StringComparison.Ordinal);
                    if (i >= 0) return Reason.Substring(0, i + key.Length);
                }
                return Reason;
            }
        }

        private string Judge()
        {
            if (Spec.Press(Force) == StatusKind.Alarm) return "OP10 압입력 " + Over(Force, Spec.PressMin, Spec.PressMax) + Spec.F1(Force) + " kN (" + Limit(Force, Spec.PressMin, Spec.PressMax, 1) + ")";
            if (Spec.Depth(Depth) == StatusKind.Alarm) return "OP10 압입 깊이 " + Over(Depth, Spec.DepthMin, Spec.DepthMax) + Spec.F2(Depth) + " mm (" + Limit(Depth, Spec.DepthMin, Spec.DepthMax, 2) + ")";
            if (Spec.Torque(Torque1) == StatusKind.Alarm) return "OP20 토크 B1 " + Over(Torque1, Spec.TorqueMin, Spec.TorqueMax) + Spec.F1(Torque1) + " N·m (" + Limit(Torque1, Spec.TorqueMin, Spec.TorqueMax, 1) + ")";
            if (Spec.Torque(Torque2) == StatusKind.Alarm) return "OP20 토크 B2 " + Over(Torque2, Spec.TorqueMin, Spec.TorqueMax) + Spec.F1(Torque2) + " N·m (" + Limit(Torque2, Spec.TorqueMin, Spec.TorqueMax, 1) + ")";
            if (Spec.Angle(Angle1) == StatusKind.Alarm) return "OP20 각도 B1 " + Angle1 + " ° 범위 밖";
            if (Spec.Angle(Angle2) == StatusKind.Alarm) return "OP20 각도 B2 " + Angle2 + " ° 범위 밖";
            return "";
        }

        private static string Over(double v, double min, double max) { return v > max ? "상한 초과 " : "하한 미달 "; }
        private static string Limit(double v, double min, double max, int dec)
        {
            return v > max ? "상한 " + max.ToString("F" + dec) : "하한 " + min.ToString("F" + dec);
        }
    }

    /// <summary>OP30 누설 시험 한 건. Valid = false → 판정 없이 "시험 무효 · 재시험".</summary>
    internal sealed class LeakResult
    {
        public readonly string Serial;
        public readonly DateTime Time;
        public readonly double Leak, Pressure;
        public readonly int Retest;   // 이 시리얼의 재시험 횟수(처음 = 0)

        public LeakResult(string serial, DateTime time, double leak, double pressure, int retest)
        {
            Serial = serial; Time = time; Leak = leak; Pressure = pressure; Retest = retest;
        }

        public bool Valid { get { return Spec.PressureValid(Pressure); } }
        public StatusKind Status { get { return !Valid ? StatusKind.Warn : Spec.Leak(Leak); } }
    }

    /// <summary>공정 상태(OP10/OP20). State: 가동 / 대기 / 알람.</summary>
    internal sealed class EquipmentState
    {
        public readonly string Op, Name, State;
        public readonly StatusKind Status;
        public readonly int Ok, Ng;

        public EquipmentState(string op, string name, string state, StatusKind status, int ok, int ng)
        {
            Op = op; Name = name; State = state; Status = status; Ok = ok; Ng = ng;
        }
    }

    /// <summary>포장 박스 한 칸 = 시리얼 (빈 칸은 빈 값).</summary>
    internal sealed class BoxState
    {
        public readonly string No;
        public readonly string[] Serials;   // 길이 12

        public BoxState(string no, string[] serials) { No = no; Serials = serials; }

        public int Filled { get { int n = 0; foreach (string s in Serials) if (s.Length > 0) n++; return n; } }
    }

    /// <summary>제품 시리얼 하나의 이력(제품 이력 조회). 공정 결과·자재 LOT는 표시용 문자열 행.</summary>
    internal sealed class SerialHistory
    {
        public readonly string Serial, WorkOrder, Box, Verdict, Summary;
        public readonly StatusKind Status;
        public readonly string[][] Processes;   // 공정, 시각, 결과 항목, 판정
        public readonly string[][] Lots;        // 자재, 품번, LOT
        public readonly string[][] Defects;     // 시각, 공정, 처분, 상태

        public SerialHistory(string serial, string workOrder, string box, string verdict, string summary, StatusKind status,
            string[][] processes, string[][] lots, string[][] defects)
        {
            Serial = serial; WorkOrder = workOrder; Box = box; Verdict = verdict; Summary = summary; Status = status;
            Processes = processes; Lots = lots; Defects = defects;
        }
    }
}
