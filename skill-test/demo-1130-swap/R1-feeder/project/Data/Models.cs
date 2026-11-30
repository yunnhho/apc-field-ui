using System;

namespace SmtFeederVerify.Data
{
    /// <summary>MES 피더 리스트의 슬롯 한 칸(GET /api/smt/feederlist slots[]).</summary>
    internal sealed class FeederSlot
    {
        public readonly int Slot;
        public readonly string PartNo;
        public readonly string PartName;
        public readonly bool Used;

        public FeederSlot(int slot, string partNo, string partName, bool used)
        {
            Slot = slot; PartNo = partNo; PartName = partName; Used = used;
        }
    }

    /// <summary>모델 하나의 피더 리스트(슬롯 1~20).</summary>
    internal sealed class FeederList
    {
        public readonly string Model;
        public readonly FeederSlot[] Slots;

        public FeederList(string model, FeederSlot[] slots)
        {
            Model = model; Slots = slots;
        }

        public FeederSlot Find(int slot)
        {
            foreach (var s in Slots) if (s.Slot == slot) return s;
            return null;
        }

        /// <summary>같은 부품 코드를 쓰는 다른 사용 슬롯(없으면 null). 오삽 안내("슬롯 nn 부품")에 쓴다.</summary>
        public FeederSlot FindOtherByPart(string partNo, int exceptSlot)
        {
            foreach (var s in Slots) if (s.Used && s.Slot != exceptSlot && s.PartNo == partNo) return s;
            return null;
        }
    }

    /// <summary>MES 릴 조회 결과(GET /api/smt/reel).</summary>
    internal sealed class ReelInfo
    {
        public readonly string PartNo;
        public readonly int RemainQty;
        public readonly int Msl;
        public readonly double ExposedHours;
        public readonly bool Hold;

        public ReelInfo(string partNo, int remainQty, int msl, double exposedHours, bool hold)
        {
            PartNo = partNo; RemainQty = remainQty; Msl = msl; ExposedHours = exposedHours; Hold = hold;
        }
    }

    /// <summary>스캔 한 쌍(슬롯 → 릴). 이어서 작업할 때 화면이 같은 판정으로 되풀이해 현재 상태를 만든다.</summary>
    internal sealed class ScanPair
    {
        public readonly int Slot;
        public readonly string ReelBarcode;
        public readonly DateTime Time;

        public ScanPair(int slot, string reelBarcode, DateTime time)
        {
            Slot = slot; ReelBarcode = reelBarcode; Time = time;
        }
    }

    /// <summary>진행 중인 셋업(작업 지시 + 지금까지의 스캔). 없으면 null.</summary>
    internal sealed class SetupSession
    {
        public readonly string WorkOrder;
        public readonly ScanPair[] Scans;

        public SetupSession(string workOrder, ScanPair[] scans)
        {
            WorkOrder = workOrder; Scans = scans;
        }
    }

    internal enum ScanResult { Ok, Mismatch, MslExceeded, Hold, UnusedSlot }

    /// <summary>스캔 한 건의 판정 결과.</summary>
    internal sealed class ScanVerdict
    {
        public readonly ScanResult Result;
        public readonly bool LowRemain;
        public readonly string Reason;

        public ScanVerdict(ScanResult result, bool lowRemain, string reason)
        {
            Result = result; LowRemain = lowRemain; Reason = reason;
        }

        public bool Accepted { get { return Result == ScanResult.Ok; } }
    }

    /// <summary>셋업 이력 한 행(거부 스캔 포함). Supervisor는 셋업 완료 승인 전에는 빈 값.</summary>
    internal sealed class SetupRecord
    {
        public readonly DateTime Time;
        public readonly string WorkOrder;
        public readonly string Model;
        public readonly int Slot;
        public readonly string ReelBarcode;
        public readonly string PartNo;
        public readonly ScanResult Result;
        public readonly bool LowRemain;
        public readonly string Reason;
        public readonly string Operator;
        public readonly string Supervisor;

        public SetupRecord(DateTime time, string workOrder, string model, int slot, string reelBarcode, string partNo,
            ScanResult result, bool lowRemain, string reason, string op, string supervisor)
        {
            Time = time; WorkOrder = workOrder; Model = model; Slot = slot; ReelBarcode = reelBarcode; PartNo = partNo;
            Result = result; LowRemain = lowRemain; Reason = reason; Operator = op; Supervisor = supervisor;
        }
    }
}
