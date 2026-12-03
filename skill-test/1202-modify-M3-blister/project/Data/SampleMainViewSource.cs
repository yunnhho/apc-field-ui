using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 11-30 22:20 시작, 12-01 12:42 현재 — 불량률 한도 초과 + 속도 저하 + 포장기 운전 중 상태로 시작한다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int SampleSpeed = 168, SampleLowMinutes = 12;
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 1, 12, 42, 0);

        private readonly WorkOrder _order = new WorkOrder("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347",
            120000, 10, 3, "REL");
        private readonly List<HourRow> _hourly;
        private readonly List<StopRecord> _stops;
        private WorkSession _session;
        private bool _running = true;

        public SampleMainViewSource()
        {
            var d = new DateTime(2026, 11, 30);
            // 펀칭, D01 실링, D02 포켓 빈칸, D03 인쇄, D04 호일 찢김. 첫 시간대(22:20~23:00)는 불량률이 한도와 같다(0.5 %).
            _hourly = new List<HourRow>
            {
                new HourRow(At(d, 22, 20), At(d, 23, 0), 4800, 16, 0, 5, 3),
                new HourRow(At(d, 23, 0), At(d, 24, 0), 11200, 32, 0, 10, 6),
                new HourRow(At(d, 24, 0), At(d, 25, 0), 9600, 28, 0, 9, 5),
                new HourRow(At(d, 25, 0), At(d, 26, 0), 6300, 17, 1, 6, 3),
                new HourRow(At(d, 26, 0), At(d, 27, 0), 3400, 9, 0, 3, 2),
                new HourRow(At(d, 27, 0), At(d, 28, 0), 8900, 26, 0, 9, 5),
                new HourRow(At(d, 28, 0), At(d, 29, 0), 10400, 34, 0, 11, 6),
                new HourRow(At(d, 29, 0), At(d, 30, 0), 7200, 46, 2, 12, 7),
                new HourRow(At(d, 30, 0), At(d, 31, 0), 5600, 18, 0, 5, 3),
                new HourRow(At(d, 31, 0), At(d, 32, 0), 11800, 38, 0, 12, 7),
                new HourRow(At(d, 32, 0), At(d, 33, 0), 6900, 41, 0, 11, 6),
                new HourRow(At(d, 33, 0), At(d, 34, 0), 9100, 58, 4, 12, 7),
                new HourRow(At(d, 34, 0), At(d, 35, 0), 4200, 13, 0, 4, 3),
                new HourRow(At(d, 35, 0), At(d, 36, 0), 8200, 26, 0, 9, 5),
                new HourRow(At(d, 36, 0), At(d, 37, 0), 9300, 31, 1, 10, 6),
            };
            // 12-01 02:10:20~02:17:20, 7분 정지(다시 운전 중). 정지 사유는 아직 안 넣었다.
            _stops = new List<StopRecord> { new StopRecord(At(d, 26, 10).AddSeconds(20), At(d, 26, 17).AddSeconds(20)) };
            _session = new WorkSession(_order, "EMP-41872", At(d, 22, 20).AddSeconds(15));
        }

        public WorkSession CurrentSession() { return _session; }

        public WorkOrder FindOrder(string orderNo)
        {
            if (orderNo == _order.OrderNo) return _order;
            if (orderNo == "WO-261130-022")   // 출고 전 지시 — 시작 거부 확인용
                return new WorkOrder(orderNo, "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0348", 96000, 10, 3, "CRTD");
            return null;
        }

        public WorkSession StartWork(WorkOrder order, string workerId)
        {
            DateTime now = DateTime.Now;
            DateTime hourStart = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
            _hourly.Clear();
            _stops.Clear();
            _hourly.Add(new HourRow(now, hourStart.AddHours(1), 0, 0, 0, 0, 0));   // 첫 시간대는 시작 시각부터
            _session = new WorkSession(order, workerId, now);
            return _session;
        }

        public WorkSession ChangeWorker(string workerId)
        {
            _session = new WorkSession(_session.Order, workerId, _session.StartedAt);
            return _session;
        }

        public ProductionSnapshot ReadProduction()
        {
            bool sampleState = _session != null && _session.Order == _order && _hourly.Count > 1;
            return new ProductionSnapshot(new List<HourRow>(_hourly), _running,
                sampleState ? SampleSpeed : ProductionRules.NormalSpeed, sampleState ? SampleLowMinutes : 0,
                new List<StopRecord>(_stops), sampleState ? SampleNow : DateTime.Now);
        }

        public void AddDefect(string code, int quantity, string reason)
        {
            int last = _hourly.Count - 1;
            _hourly[last] = _hourly[last].Add(code, quantity);
        }

        public void AddStopReason(DateTime stopStart, string reason, string detail, string signerId)
        {
            int i = _stops.FindIndex(s => s.Start == stopStart);
            if (i < 0) throw new ArgumentException("정지 기록을 찾을 수 없습니다: " + stopStart);
            _stops[i] = _stops[i].WithReason(reason, detail, signerId, DateTime.Now);
        }

        public bool SubmitResult(ClosingRecord record)
        {
            _session = null;
            return true;
        }

        private static DateTime At(DateTime day, int hour, int minute) { return day.AddHours(hour).AddMinutes(minute); }
    }
}
