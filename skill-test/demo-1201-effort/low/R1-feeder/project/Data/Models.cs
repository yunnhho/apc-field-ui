using System;
using System.Collections.Generic;

namespace SmtFeederVerify.Data
{
    /// <summary>MES 4-1 slots[] 한 건.</summary>
    internal sealed class SlotSpec
    {
        public SlotSpec(int slot, string partNo, string partName, bool used)
        {
            Slot = slot; PartNo = partNo; PartName = partName; Used = used;
        }
        public readonly int Slot;
        public readonly string PartNo;
        public readonly string PartName;
        public readonly bool Used;
    }

    /// <summary>MES 4-1 피더 리스트.</summary>
    internal sealed class FeederList
    {
        public const int SlotCount = 20;

        public FeederList(string wo, string model, IList<SlotSpec> slots)
        {
            Wo = wo; Model = model; Slots = slots;
        }
        public readonly string Wo;
        public readonly string Model;
        public readonly IList<SlotSpec> Slots;

        public SlotSpec Get(int slot) { return Slots[slot - 1]; }
        public int UsedCount { get { int n = 0; foreach (var s in Slots) if (s.Used) n++; return n; } }
    }

    /// <summary>MES 4-2 릴 정보.</summary>
    internal sealed class ReelInfo
    {
        public ReelInfo(string partNo, int remainQty, int msl, double exposedHours, bool hold)
        {
            PartNo = partNo; RemainQty = remainQty; Msl = msl; ExposedHours = exposedHours; Hold = hold;
        }
        public readonly string PartNo;
        public readonly int RemainQty;
        public readonly int Msl;
        public readonly double ExposedHours;
        public readonly bool Hold;
    }

    /// <summary>MES 4-3 슬롯별 결과 한 건.</summary>
    internal sealed class SlotResult
    {
        public SlotResult(int slot, string reelBarcode, string partNo, string verdict, DateTime scannedAt)
        {
            Slot = slot; ReelBarcode = reelBarcode; PartNo = partNo; Verdict = verdict; ScannedAt = scannedAt;
        }
        public readonly int Slot;
        public readonly string ReelBarcode;
        public readonly string PartNo;
        public readonly string Verdict;
        public readonly DateTime ScannedAt;
    }

    /// <summary>MES 4-3 셋업 결과.</summary>
    internal sealed class SetupResult
    {
        public SetupResult(string wo, string model, string line, IList<SlotResult> slots, string worker, string foreman, DateTime completedAt)
        {
            Wo = wo; Model = model; Line = line; Slots = slots; Worker = worker; Foreman = foreman; CompletedAt = completedAt;
        }
        public readonly string Wo;
        public readonly string Model;
        public readonly string Line;
        public readonly IList<SlotResult> Slots;
        public readonly string Worker;
        public readonly string Foreman;
        public readonly DateTime CompletedAt;
    }

    /// <summary>셋업 이력 한 행(거부 스캔 포함).</summary>
    internal sealed class HistoryRecord
    {
        public HistoryRecord(DateTime at, string wo, string model, int slot, string reelBarcode, string partNo,
            string verdict, bool warn, string reason, string worker, string foreman)
        {
            At = at; Wo = wo; Model = model; Slot = slot; ReelBarcode = reelBarcode; PartNo = partNo;
            Verdict = verdict; Warn = warn; Reason = reason; Worker = worker; Foreman = foreman;
        }
        public readonly DateTime At;
        public readonly string Wo;
        public readonly string Model;
        public readonly int Slot;
        public readonly string ReelBarcode;
        public readonly string PartNo;
        public readonly string Verdict;   // FeederJudge.Verdict* 문자열
        public readonly bool Warn;        // OK + 잔량 경고
        public readonly string Reason;
        public readonly string Worker;
        public readonly string Foreman;
    }
}
