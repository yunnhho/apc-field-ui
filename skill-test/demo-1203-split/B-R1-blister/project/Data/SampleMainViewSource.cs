using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 시간대 줄에서 총 펀칭·유형별 불량을 모두 합산해 서로 맞춘다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Day = new DateTime(2026, 11, 29);
        private const string SampleWorker = "EMP-41872";
        private const int SampleSpeed = 188;       // 정상 240의 80 %(192) 미만
        private const int SampleLowMinutes = 14;

        private readonly OrderInfo _sampleOrder = new OrderInfo("WO-261130-021", "AP500-30",
            "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 120000, 10, 3, PackRules.ReleasedStatus);
        private JobState _job;
        private readonly List<HourRow> _hours = new List<HourRow>();
        private readonly List<string> _log = new List<string>();

        public SampleMainViewSource()
        {
            _job = new JobState(_sampleOrder, SampleWorker, Day.AddHours(20).AddMinutes(30));
            // 시작 전날 20:30 → 첫 시간대는 시작 시각부터. 불량은 (실링, 포켓 빈칸, 인쇄, 호일 찢김).
            // 합계: 총 펀칭 8,765 · 불량 50(0.57 %). 01시대는 2 / 400 = 0.5 %로 한도와 같아 정상.
            int[][] rows =
            {
                new[] { 248, 1, 0, 0, 0 }, new[] { 512, 2, 0, 0, 0 }, new[] { 505, 1, 0, 1, 0 }, new[] { 498, 2, 1, 0, 0 },
                new[] { 520, 1, 0, 1, 0 }, new[] { 398, 1, 0, 1, 0 }, new[] { 515, 1, 0, 0, 1 }, new[] { 507, 1, 0, 1, 0 },
                new[] { 502, 2, 0, 0, 0 }, new[] { 511, 1, 0, 0, 1 }, new[] { 506, 2, 0, 1, 0 }, new[] { 497, 1, 0, 0, 0 },
                new[] { 519, 1, 0, 1, 0 }, new[] { 503, 2, 2, 0, 0 }, new[] { 510, 1, 0, 0, 0 }, new[] { 438, 3, 9, 2, 1 },
                new[] { 521, 1, 0, 1, 0 }, new[] { 505, 1, 0, 1, 0 },
            };
            DateTime at = _job.StartedAt;
            foreach (int[] r in rows)
            {
                DateTime end = at.Date.AddHours(at.Hour + 1);
                _hours.Add(new HourRow(at, end, r[0], new DefectCounts(r[1], r[2], r[3], r[4])));
                at = end;
            }
        }

        public OrderLookup FindOrder(string workOrder)
        {
            if (workOrder == _sampleOrder.WorkOrder) return new OrderLookup(_sampleOrder, "");
            if (workOrder == "WO-261130-020")
                return new OrderLookup(null, "작업 지시 " + workOrder + "는 출고 전입니다 (상태 CRTD). REL(출고됨) 지시만 시작할 수 있습니다.");
            return new OrderLookup(null, "SAP에서 작업 지시를 찾지 못했습니다: " + workOrder);
        }

        public JobState GetJob() { return _job; }

        public JobState StartJob(OrderInfo order, string workerBadge)
        {
            _job = new JobState(order, workerBadge, DateTime.Now);
            _hours.Clear();
            return _job;
        }

        public void ChangeWorker(string workerBadge)
        {
            _log.Add("교대 " + _job.WorkerBadge + " → " + workerBadge);
            _job = new JobState(_job.Order, workerBadge, _job.StartedAt);
        }

        public CounterSnapshot GetCounter()
        {
            int total = 0;
            foreach (HourRow h in _hours) total += h.Good + h.Defects.Total;
            return new CounterSnapshot(total, GetDefects().PocketEmpty, true, SampleSpeed, SampleLowMinutes);
        }

        public DefectCounts GetDefects()
        {
            int a = 0, b = 0, c = 0, d = 0;
            foreach (HourRow h in _hours) { a += h.Defects.Seal; b += h.Defects.PocketEmpty; c += h.Defects.Print; d += h.Defects.FoilTear; }
            return new DefectCounts(a, b, c, d);
        }

        public IList<HourRow> GetHourly() { return _hours.AsReadOnly(); }

        public void AddManualDefect(string code, int quantity, string reason)
        {
            _log.Add(code + " " + quantity + " " + reason);
            HourRow last = _hours[_hours.Count - 1];
            DefectCounts d = last.Defects;
            int seal = d.Seal + (code == "D01" ? quantity : 0);
            int print = d.Print + (code == "D03" ? quantity : 0);
            int foil = d.FoilTear + (code == "D04" ? quantity : 0);
            // 입력한 만큼 총 펀칭은 그대로, 양품에서 옮겨 간다(양품 = 총 펀칭 − 불량).
            _hours[_hours.Count - 1] = new HourRow(last.Start, last.End, last.Good - quantity, new DefectCounts(seal, d.PocketEmpty, print, foil));
        }

        public bool SaveResult(ResultRecord record) { return true; }

        public void EndJob(bool sent) { _job = null; _hours.Clear(); }
    }
}
