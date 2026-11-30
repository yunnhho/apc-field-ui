using System;
using System.Linq;

namespace CellMatchStack.Data
{
    /// <summary>모듈 1개의 적층 상태: 자리 1~12, 거부 셀은 빼기 전까지 자리에 남는다.</summary>
    internal sealed class ModuleStack
    {
        public const int SlotCount = 12;
        private readonly StackSlot[] _slots = new StackSlot[SlotCount];

        public ModuleStack()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = StackSlot.Empty(i + 1);
        }

        public StackSlot[] Slots { get { return (StackSlot[])_slots.Clone(); } }

        public int OkCount { get { return _slots.Count(s => s.State == SlotState.Ok); } }
        public bool HasReject { get { return RejectNumber > 0; } }
        public bool IsFull { get { return OkCount == SlotCount; } }

        /// <summary>거부 셀이 있는 자리 번호(없으면 0).</summary>
        public int RejectNumber { get { var r = _slots.FirstOrDefault(s => s.State == SlotState.Reject); return r == null ? 0 : r.Number; } }

        /// <summary>다음에 채울 자리 번호(없으면 0).</summary>
        public int NextNumber { get { var e = _slots.FirstOrDefault(s => s.State == SlotState.Empty); return e == null ? 0 : e.Number; } }

        /// <summary>가장 나중에 스캔한 셀의 자리(없으면 null).</summary>
        public StackSlot LastFilled { get { return _slots.LastOrDefault(s => s.State != SlotState.Empty); } }

        /// <summary>기준 셀 = 첫 번째로 쌓은 셀(1번 자리가 OK일 때).</summary>
        public CellMeasure Reference { get { return _slots[0].State == SlotState.Ok ? _slots[0].Cell : null; } }

        /// <summary>OK 셀의 전압 편차 최대 절댓값(0.1 mV 단위).</summary>
        public int MaxVoltDevDmv { get { return _slots.Where(s => s.State == SlotState.Ok).Select(s => Math.Abs(s.VoltDevDmv)).DefaultIfEmpty(0).Max(); } }

        /// <summary>스캔을 받을 수 없는 이유(받을 수 있으면 null).</summary>
        public string BlockReason()
        {
            if (HasReject) return RejectNumber + "번 자리의 거부 셀을 먼저 빼세요.";
            if (IsFull) return SlotCount + "장이 모두 적층됐습니다. 적층 확정을 누르세요.";
            return null;
        }

        /// <summary>적층 확정을 막는 이유(확정할 수 있으면 빈 문자열).</summary>
        public string ConfirmBlockReason()
        {
            string count = OkCount < SlotCount ? "적층 " + OkCount + "/" + SlotCount : "";
            string reject = HasReject ? "거부 셀 빼기 필요" : "";
            return count.Length > 0 && reject.Length > 0 ? count + " · " + reject : count + reject;
        }

        public StackSlot Place(CellMeasure cell)
        {
            if (BlockReason() != null) throw new InvalidOperationException(BlockReason());
            int number = NextNumber;
            var dup = _slots.FirstOrDefault(s => s.State == SlotState.Ok && s.Cell.Id == cell.Id);
            var slot = MatchRules.Judge(number, cell, number == 1 ? null : Reference, dup == null ? 0 : dup.Number);
            _slots[number - 1] = slot;
            return slot;
        }

        public void RemoveReject()
        {
            int n = RejectNumber;
            if (n > 0) _slots[n - 1] = StackSlot.Empty(n);
        }
    }
}
