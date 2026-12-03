using System;
using System.Collections.Generic;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플. 카운터·불량 누계는 시간대 표에서 계산해 서로 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private readonly Dictionary<string, OrderInfo> _orders = new Dictionary<string, OrderInfo>(StringComparer.OrdinalIgnoreCase);
        private JobInfo _job;
        private List<SlotInfo> _slots = new List<SlotInfo>();

        public SampleMainViewSource()
        {
            const string name = "아세트펜정 500mg 10정×3블리스터";
            Add(new OrderInfo("WO-261130-021", "AP500-30", name, "B2611-0347", 120000, 10, 3, OrderInfo.ReleasedStatus));
            Add(new OrderInfo("WO-261130-022", "AP500-30", name, "B2611-0348", 90000, 10, 3, OrderInfo.ReleasedStatus));
            Add(new OrderInfo("WO-261130-023", "AP250-30", "아세트펜정 250mg 10정×3블리스터", "B2611-0352", 60000, 10, 3, "CRTD"));

            // 진행 중인 작업 한 건(전날 19:30 시작, 17개 시간대). 포켓 빈칸 4건 한 시간대(02:00~03:00), 불량률이 한도와 같은 시간대(20:00~21:00: 3 / 600).
            _job = new JobInfo(_orders["WO-261130-021"], "EMP-41872", new DateTime(2026, 11, 29, 19, 30, 0));
            //            시간대          양품  D01 D02 D03 D04
            _slots.Add(new SlotInfo("19:30~20:00", 279, 0, 0, 1, 0));
            _slots.Add(new SlotInfo("20:00~21:00", 597, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("21:00~22:00", 697, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("22:00~23:00", 637, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("23:00~00:00", 538, 1, 0, 0, 1));
            _slots.Add(new SlotInfo("00:00~01:00", 636, 2, 0, 1, 1));
            _slots.Add(new SlotInfo("01:00~02:00", 607, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("02:00~03:00", 512, 2, 4, 1, 1));
            _slots.Add(new SlotInfo("03:00~04:00", 617, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("04:00~05:00", 643, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("05:00~06:00", 598, 1, 0, 0, 1));
            _slots.Add(new SlotInfo("06:00~07:00", 623, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("07:00~08:00", 655, 2, 0, 1, 2));
            _slots.Add(new SlotInfo("08:00~09:00", 621, 1, 0, 1, 1));
            _slots.Add(new SlotInfo("09:00~10:00", 617, 2, 0, 0, 1));
            _slots.Add(new SlotInfo("10:00~11:00", 596, 1, 0, 1, 2));
            _slots.Add(new SlotInfo("11:00~12:00", 298, 1, 0, 0, 1));
        }

        private void Add(OrderInfo order) { _orders[order.WorkOrder] = order; }

        public OrderInfo FindOrder(string workOrder)
        {
            OrderInfo order;
            return _orders.TryGetValue(workOrder, out order) ? order : null;
        }

        public JobInfo GetJob() { return _job; }

        public JobInfo StartJob(OrderInfo order, string operatorId)
        {
            var now = DateTime.Now;
            _job = new JobInfo(order, operatorId, now);
            _slots = new List<SlotInfo> { new SlotInfo(now.ToString("HH:mm") + "~" + now.AddHours(1).ToString("HH") + ":00", 0, 0, 0, 0, 0) };
            return _job;
        }

        public CounterInfo GetCounter()
        {
            // 운전 중, 속도는 정상 240의 80 %(192) 미만으로 12분째.
            return new CounterInfo(_slots.Sum(s => s.Punch), _slots.Sum(s => s.PocketBlank), _job != null, _job != null ? 176 : 0, _job != null ? 12 : 0);
        }

        public SlotInfo[] GetSlots() { return _slots.ToArray(); }

        public DefectCount[] GetDefects()
        {
            return new[]
            {
                new DefectCount(DefectTypes.Sealing, "실링 불량", false, _slots.Sum(s => s.Sealing)),
                new DefectCount(DefectTypes.PocketBlank, "포켓 빈칸", true, _slots.Sum(s => s.PocketBlank)),
                new DefectCount(DefectTypes.Printing, "인쇄 불량", false, _slots.Sum(s => s.Printing)),
                new DefectCount(DefectTypes.FoilTear, "호일 찢김", false, _slots.Sum(s => s.FoilTear)),
            };
        }

        public void AddManualDefect(string code, int qty, string reason, string approverId)
        {
            if (_slots.Count == 0) return;
            int last = _slots.Count - 1;
            _slots[last] = _slots[last].WithManualDefect(code, qty);
        }

        public bool CloseJob(string operatorId, string qaId)
        {
            _job = null;
            _slots = new List<SlotInfo>();
            return true;
        }
    }
}
