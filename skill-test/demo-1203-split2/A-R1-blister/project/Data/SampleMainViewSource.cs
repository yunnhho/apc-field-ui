using System;
using System.Collections.Generic;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터: 2026-11-30 13:42 현재, WO-261130-021 진행 중.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private JobState _job;

        public SampleMainViewSource()
        {
            var order = Find("WO-261130-021");
            // 총 펀칭 / D01 실링 / D02 포켓 빈칸 / D03 인쇄 / D04 호일 찢김. 09~10시는 불량률이 한도와 같은 행(0.5 %).
            var hours = new List<HourRow>
            {
                new HourRow("01:05~02:00", 13100, 30, 0, 9, 6),
                new HourRow("02:00~03:00", 14050, 38, 0, 11, 7),
                new HourRow("03:00~04:00", 13720, 29, 1, 10, 6),
                new HourRow("04:00~05:00", 13980, 35, 0, 12, 8),
                new HourRow("05:00~06:00", 13860, 31, 0, 8, 5),
                new HourRow("06:00~07:00", 12950, 32, 0, 10, 7),
                new HourRow("07:00~08:00", 14020, 36, 0, 12, 6),
                new HourRow("08:00~09:00", 13880, 52, 1, 14, 12),
                new HourRow("09:00~10:00", 14000, 40, 0, 17, 13),
                new HourRow("10:00~11:00", 13640, 27, 0, 9, 6),
                new HourRow("11:00~12:00", 12300, 24, 2, 8, 5),
                new HourRow("12:00~13:00", 13900, 33, 0, 10, 8),
                new HourRow("13:00~14:00", 9800, 25, 1, 6, 4),
            };
            _job = new JobState(order, "EMP-41872", new DateTime(2026, 11, 30, 1, 5, 0), hours);
        }

        public MachineState ReadMachine() { return new MachineState(_job != null, 176, 12); }

        public OrderInfo FindOrder(string workOrder) { return Find(workOrder); }

        public JobState CurrentJob() { return _job; }

        public void StartJob(OrderInfo order, string worker)
        {
            string label = DateTime.Now.ToString("HH:mm") + "~" + DateTime.Now.AddHours(1).ToString("HH:00");
            _job = new JobState(order, worker, DateTime.Now, new List<HourRow> { new HourRow(label, 0, 0, 0, 0, 0) });
        }

        public void AddDefect(string code, int quantity, string reason)
        {
            // 샘플: 진행 중인 마지막 시간대에 쌓는다. 사유는 실제 구현이 이력으로 남긴다.
            var hours = _job.Hours.ToList();
            hours[hours.Count - 1] = hours[hours.Count - 1].WithDefect(code, quantity);
            _job = new JobState(_job.Order, _job.Worker, _job.StartedAt, hours);
        }

        public bool CloseJob(string worker, string qa)
        {
            _job = null;
            return true;
        }

        private static OrderInfo Find(string workOrder)
        {
            switch (workOrder)
            {
                case "WO-261130-021":
                    return new OrderInfo(workOrder, "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 200000, 10, 3, OrderInfo.StatusReleased);
                case "WO-261130-022":
                    return new OrderInfo(workOrder, "AP250-20", "아세트펜정 250mg 10정×2블리스터", "B2611-0351", 80000, 10, 2, OrderInfo.StatusReleased);
                case "WO-261130-023":
                    return new OrderInfo(workOrder, "IB400-30", "이부펜정 400mg 10정×3블리스터", "B2611-0358", 90000, 10, 3, "CRTD");
                default:
                    return null;
            }
        }
    }
}
