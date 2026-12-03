using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플. 시간대 합계 = 카운터(총 펀칭 86,220 · 불량 494 = 비전 6 + 수동 488).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Day = new DateTime(2026, 11, 30);
        private readonly OrderInfo _order = new OrderInfo("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347",
            1200000, 10, 3, "EMP-41872", Day.AddHours(7).AddMinutes(30));
        private readonly List<HourSlot> _hourly = new List<HourSlot>();
        private Counters _counters = new Counters(86220, 6, 260, 148, 80);

        public SampleMainViewSource()
        {
            // 07:30 시작(첫 시간대는 07:30부터), 13:00~14:00은 진행 중. 08:00대는 한도와 같은 0.5 %(정상), 10:00대는 초과.
            Add(7, 30, 8, 0, 6900, 21, 0);
            Add(8, 0, 9, 0, 14400, 72, 1);
            Add(9, 0, 10, 0, 14160, 58, 0);
            Add(10, 0, 11, 0, 13800, 190, 3);
            Add(11, 0, 12, 0, 12600, 40, 0);
            Add(12, 0, 13, 0, 14280, 61, 0);
            Add(13, 0, 14, 0, 10080, 52, 2);
        }

        private void Add(int h1, int m1, int h2, int m2, int punch, int defects, int vision)
        {
            _hourly.Add(new HourSlot(Day.AddHours(h1).AddMinutes(m1), Day.AddHours(h2).AddMinutes(m2), punch, defects, vision));
        }

        public OrderInfo GetOrder() { return _order; }
        public Counters GetCounters() { return _counters; }
        public IList<HourSlot> GetHourly() { return _hourly; }
        public SpeedInfo GetSpeed() { return new SpeedInfo(168, 240, 14); }
        public bool IsMachineRunning() { return true; }

        public void AddManualDefect(string code, int qty)
        {
            var c = _counters;
            _counters = new Counters(c.Punch, c.VisionReject,
                c.Sealing + (code == "D01" ? qty : 0), c.Printing + (code == "D03" ? qty : 0), c.Foil + (code == "D04" ? qty : 0));
            var last = _hourly[_hourly.Count - 1];   // 진행 중 시간대에 더한다
            _hourly[_hourly.Count - 1] = new HourSlot(last.From, last.To, last.Punch, last.Defects + qty, last.VisionRejects);
        }

        public void CloseOrder(string workerId, string qaId) { /* 샘플: 전송 없음 */ }
    }
}
