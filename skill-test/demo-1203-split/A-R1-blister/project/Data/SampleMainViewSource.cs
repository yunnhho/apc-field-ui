using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플(20시간 걸친 지시). 속도 저하 12분째 + 포켓 빈칸 시간대 3곳 + 불량률 한도 초과 1곳 + 한도와 같은(2/400 = 0.5 %) 1곳.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly OrderInfo Sample = new OrderInfo("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터",
            "B2611-0347", 120000, 10, 3, "REL");

        private readonly List<HourRow> _hours = new List<HourRow>
        {
            new HourRow("19:20~20:00", 260, 1, 0, 0, 0),
            new HourRow("20:00~21:00", 420, 1, 0, 1, 0),
            new HourRow("21:00~22:00", 430, 2, 0, 0, 0),
            new HourRow("22:00~23:00", 400, 1, 1, 0, 0),
            new HourRow("23:00~00:00", 410, 0, 0, 1, 0),
            new HourRow("00:00~01:00", 390, 1, 0, 0, 1),
            new HourRow("01:00~02:00", 380, 1, 0, 1, 0),
            new HourRow("02:00~03:00", 400, 1, 0, 0, 0),
            new HourRow("03:00~04:00", 200, 0, 0, 0, 0),
            new HourRow("04:00~05:00", 420, 2, 0, 0, 0),
            new HourRow("05:00~06:00", 400, 1, 0, 1, 0),
            new HourRow("06:00~07:00", 410, 0, 0, 0, 0),
            new HourRow("07:00~08:00", 430, 1, 0, 1, 0),
            new HourRow("08:00~09:00", 420, 0, 2, 0, 0),
            new HourRow("09:00~10:00", 400, 1, 0, 0, 0),
            new HourRow("10:00~11:00", 410, 2, 0, 0, 1),
            new HourRow("11:00~12:00", 380, 0, 0, 1, 0),
            new HourRow("12:00~13:00", 230, 0, 0, 0, 0),
            new HourRow("13:00~14:00", 420, 1, 1, 0, 0),
            new HourRow("14:00~15:00", 310, 1, 0, 0, 0),
        };

        private JobSnapshot _job = new JobSnapshot(Sample, "EMP-41872", new DateTime(2026, 11, 29, 19, 20, 14));

        public JobSnapshot GetJob() { return _job; }

        public OrderInfo FindOrder(string orderNo, out string error)
        {
            error = null;
            if (orderNo == Sample.OrderNo) return Sample;
            error = "SAP에서 찾을 수 없는 작업 지시입니다: " + orderNo;
            return null;
        }

        public JobSnapshot StartJob(OrderInfo order, string workerBadge)
        {
            _job = new JobSnapshot(order, workerBadge, DateTime.Now);
            return _job;
        }

        public MachineState ReadMachine()
        {
            int punched = 0, vision = 0;
            foreach (var h in _hours) { punched += h.Punched; vision += h.Defects[PackJudge.VisionIndex]; }
            return new MachineState(punched, vision, true, 182, 12);
        }

        public IList<HourRow> GetHourly() { return _hours.AsReadOnly(); }

        public void AddManualDefect(int typeIndex, int qty, string reason)
        {
            int last = _hours.Count - 1;
            _hours[last] = _hours[last].WithAdded(typeIndex, qty);
        }

        public bool CloseJob(CloseResult result)
        {
            _job = null;
            return true;
        }
    }
}
