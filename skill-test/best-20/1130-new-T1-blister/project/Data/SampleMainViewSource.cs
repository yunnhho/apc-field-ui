using System.Collections.Generic;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 시간대 합계가 양품 9,400 · 불량 58(실링 26·빈칸 2·인쇄 19·호일 13)과 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int SampleCurrentHour = 13;

        private readonly WorkOrder[] _orders =
        {
            new WorkOrder("WO-261130-003", "아세트펜정 500mg", "B2611-0347", 120000, 10, 3),
            new WorkOrder("WO-261130-004", "이부프로펜정 200mg", "B2611-0352", 90000, 10, 2),
        };

        private WorkOrder _active;
        private List<HourlyRecord> _records = new List<HourlyRecord>();

        public SampleMainViewSource()
        {
            _active = _orders[0];
            // 작업 지시를 전날 23시에 시작해 오늘 13시까지(정지·교체 포함). 시간, 양품, 실링, 포켓 빈칸, 인쇄, 호일 찢김
            _records.Add(new HourlyRecord(23, 520, 2, 0, 1, 0));
            _records.Add(new HourlyRecord(0, 610, 2, 0, 2, 1));
            _records.Add(new HourlyRecord(1, 740, 3, 0, 1, 1));
            _records.Add(new HourlyRecord(2, 180, 0, 0, 1, 0));
            _records.Add(new HourlyRecord(3, 690, 2, 0, 2, 0));
            _records.Add(new HourlyRecord(4, 770, 3, 0, 1, 1));
            _records.Add(new HourlyRecord(5, 650, 2, 0, 2, 1));
            _records.Add(new HourlyRecord(6, 510, 1, 0, 1, 1));
            _records.Add(new HourlyRecord(7, 330, 1, 0, 0, 0));
            _records.Add(new HourlyRecord(8, 860, 3, 0, 2, 1));
            _records.Add(new HourlyRecord(9, 720, 1, 0, 1, 1));
            _records.Add(new HourlyRecord(10, 580, 2, 0, 1, 0));
            _records.Add(new HourlyRecord(11, 800, 1, 2, 2, 2));
            _records.Add(new HourlyRecord(12, 640, 2, 0, 2, 1));
            _records.Add(new HourlyRecord(13, 800, 1, 0, 0, 1));
        }

        public WorkOrder GetActiveWorkOrder() { return _active; }

        public WorkOrder FindWorkOrder(string code) { return _orders.FirstOrDefault(o => o.Code == code); }

        public void StartWorkOrder(string code)
        {
            _active = FindWorkOrder(code);
            _records = new List<HourlyRecord> { new HourlyRecord(SampleCurrentHour, 0, 0, 0, 0, 0) };
        }

        public int GetQuantity(QtyKind kind) { return _records.Sum(r => r.Get(kind)); }

        public IList<HourlyRecord> GetHourlyRecords() { return _records.ToList(); }

        public void AddQuantity(QtyKind kind, int blisters)
        {
            int last = _records.Count - 1;
            _records[last] = _records[last].Add(kind, blisters);
        }

        public void CloseWorkOrder(string workerBadge, string qaBadge)
        {
            _active = null;
            _records = new List<HourlyRecord>();
        }
    }
}
