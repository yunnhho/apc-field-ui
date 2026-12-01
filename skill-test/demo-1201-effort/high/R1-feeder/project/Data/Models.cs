using System;
using System.Collections.Generic;
using System.Linq;
using APC.UI.Theming;

namespace SmtFeederVerify.Data
{
    /// <summary>스캔 한 건의 판정 결과(요구사항 5절).</summary>
    internal enum ScanVerdict { Ok, OkLowQty, Mismatch, UnusedSlot, MslExceeded, Hold, NotFound }

    /// <summary>이력 조회의 판정 조건(전체/OK/불일치/MSL 초과/보류/미사용 슬롯). 콤보 순서와 같다.</summary>
    internal enum VerdictFilter { All, Ok, Mismatch, MslExceeded, Hold, UnusedSlot }

    /// <summary>MES 피더 리스트의 슬롯 한 줄 (GET /api/smt/feederlist slots[]).</summary>
    internal sealed class FeederSlot
    {
        public FeederSlot(int slot, string partNo, string partName, bool used)
        {
            Slot = slot; PartNo = partNo; PartName = partName; Used = used;
        }

        public int Slot { get; }
        public string PartNo { get; }
        public string PartName { get; }
        public bool Used { get; }
    }

    /// <summary>MES 피더 리스트 (모델 + 슬롯 1~20).</summary>
    internal sealed class FeederList
    {
        public FeederList(string model, IList<FeederSlot> slots)
        {
            Model = model; Slots = slots;
        }

        public string Model { get; }
        public IList<FeederSlot> Slots { get; }
        public int UsedCount { get { return Slots.Count(s => s.Used); } }

        public FeederSlot Find(int slot) { return Slots.FirstOrDefault(s => s.Slot == slot); }
    }

    /// <summary>MES 릴 조회 결과 (GET /api/smt/reel). msl 0 = MSL 없음.</summary>
    internal sealed class ReelInfo
    {
        public ReelInfo(string partNo, int remainQty, int msl, double exposedHours, bool hold)
        {
            PartNo = partNo; RemainQty = remainQty; Msl = msl; ExposedHours = exposedHours; Hold = hold;
        }

        public string PartNo { get; }
        public int RemainQty { get; }
        public int Msl { get; }
        public double ExposedHours { get; }
        public bool Hold { get; }
    }

    /// <summary>슬롯에 꽂혀 OK로 받아들인 릴.</summary>
    internal sealed class SlotFill
    {
        public SlotFill(int slot, string reelBarcode, ReelInfo reel, DateTime time)
        {
            Slot = slot; ReelBarcode = reelBarcode; PartNo = reel.PartNo; RemainQty = reel.RemainQty;
            Msl = reel.Msl; ExposedHours = reel.ExposedHours; Time = time;
        }

        public int Slot { get; }
        public string ReelBarcode { get; }
        public string PartNo { get; }
        public int RemainQty { get; }
        public int Msl { get; }
        public double ExposedHours { get; }
        public DateTime Time { get; }
        public bool LowQty { get { return RemainQty < ReelJudge.LowQtyThreshold; } }
    }

    /// <summary>스캔 기록(거부 포함). 메인 화면의 최근 스캔과 이력 조회가 같이 쓴다.</summary>
    internal sealed class ScanRecord
    {
        public ScanRecord(DateTime time, string workOrder, string model, int slot, string reelBarcode, string partNo,
            ScanVerdict verdict, string reason, string operatorId, string supervisorId)
        {
            Time = time; WorkOrder = workOrder; Model = model; Slot = slot; ReelBarcode = reelBarcode; PartNo = partNo;
            Verdict = verdict; Reason = reason; OperatorId = operatorId; SupervisorId = supervisorId;
        }

        public DateTime Time { get; }
        public string WorkOrder { get; }
        public string Model { get; }
        public int Slot { get; }
        public string ReelBarcode { get; }
        public string PartNo { get; }
        public ScanVerdict Verdict { get; }
        public string Reason { get; }
        public string OperatorId { get; }
        public string SupervisorId { get; }
        public bool Accepted { get { return Verdict == ScanVerdict.Ok || Verdict == ScanVerdict.OkLowQty; } }
    }

    /// <summary>PC에 남아 있는 진행 중 셋업(재시작 후 이어서 하기 위함). 없으면 source가 null을 준다.</summary>
    internal sealed class SetupSession
    {
        public SetupSession(string workOrder, FeederList list, string operatorId, IList<SlotFill> fills,
            IList<ScanRecord> scans, bool completed, string supervisorId)
        {
            WorkOrder = workOrder; List = list; OperatorId = operatorId; Fills = fills; Scans = scans;
            Completed = completed; SupervisorId = supervisorId;
        }

        public string WorkOrder { get; }
        public FeederList List { get; }
        public string OperatorId { get; }
        public IList<SlotFill> Fills { get; }
        /// <summary>최신이 앞.</summary>
        public IList<ScanRecord> Scans { get; }
        public bool Completed { get; }
        public string SupervisorId { get; }
    }

    /// <summary>셋업 결과 저장 항목 (POST /api/smt/setup-result). 라인 코드는 source가 붙인다.</summary>
    internal sealed class SetupResult
    {
        public SetupResult(string workOrder, string model, IList<SlotFill> fills, string operatorId, string supervisorId, DateTime completedAt)
        {
            WorkOrder = workOrder; Model = model; Fills = fills; OperatorId = operatorId; SupervisorId = supervisorId; CompletedAt = completedAt;
        }

        public string WorkOrder { get; }
        public string Model { get; }
        public IList<SlotFill> Fills { get; }
        public string OperatorId { get; }
        public string SupervisorId { get; }
        public DateTime CompletedAt { get; }
    }

    /// <summary>이력 조회 조건(요구사항 8절). null/0 = 전체.</summary>
    internal sealed class HistoryQuery
    {
        public HistoryQuery(DateTime from, DateTime to, string workOrder, int slot, VerdictFilter filter)
        {
            From = from.Date; To = to.Date; WorkOrder = workOrder; Slot = slot; Filter = filter;
        }

        public DateTime From { get; }
        public DateTime To { get; }
        public string WorkOrder { get; }
        public int Slot { get; }
        public VerdictFilter Filter { get; }

        public bool Matches(ScanRecord r)
        {
            if (r.Time.Date < From || r.Time.Date > To) return false;
            if (WorkOrder != null && r.WorkOrder != WorkOrder) return false;
            if (Slot != 0 && r.Slot != Slot) return false;
            switch (Filter)
            {
                case VerdictFilter.Ok: return r.Accepted;   // OK + 잔량 경고(판정은 OK)
                case VerdictFilter.Mismatch: return r.Verdict == ScanVerdict.Mismatch;
                case VerdictFilter.MslExceeded: return r.Verdict == ScanVerdict.MslExceeded;
                case VerdictFilter.Hold: return r.Verdict == ScanVerdict.Hold;
                case VerdictFilter.UnusedSlot: return r.Verdict == ScanVerdict.UnusedSlot;
                default: return true;
            }
        }
    }

    internal sealed class JudgeResult
    {
        public JudgeResult(ScanVerdict verdict, string reason) { Verdict = verdict; Reason = reason; }

        public ScanVerdict Verdict { get; }
        public string Reason { get; }
        public bool Accepted { get { return Verdict == ScanVerdict.Ok || Verdict == ScanVerdict.OkLowQty; } }
    }

    internal static class ScanVerdictText
    {
        public static string Word(ScanVerdict v)
        {
            switch (v)
            {
                case ScanVerdict.Ok: return "OK";
                case ScanVerdict.OkLowQty: return "잔량 경고";
                case ScanVerdict.Mismatch: return "불일치";
                case ScanVerdict.UnusedSlot: return "미사용 슬롯";
                case ScanVerdict.MslExceeded: return "MSL 초과";
                case ScanVerdict.Hold: return "보류";
                default: return "조회 실패";
            }
        }

        public static StatusKind Kind(ScanVerdict v)
        {
            if (v == ScanVerdict.Ok) return StatusKind.Run;
            if (v == ScanVerdict.OkLowQty) return StatusKind.Warn;
            return StatusKind.Alarm;
        }
    }
}
