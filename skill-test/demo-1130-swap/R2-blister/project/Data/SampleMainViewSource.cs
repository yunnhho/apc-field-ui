using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플. 시간대별 표에서 총계를 만들어 카운터·불량 합계·표가 서로 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        // 시간대, 총 펀칭, D01 실링, D02 포켓 빈칸(비전), D03 인쇄, D04 호일 찢김 — 시작 02:30:12 (정시가 아님)
        private static readonly object[][] SampleHours =
        {
            new object[] { "02:30~03:00",  6900, 18, 0,  6, 2 },
            new object[] { "03:00~04:00", 13920, 40, 0, 14, 6 },
            new object[] { "04:00~05:00", 13860, 45, 2, 15, 6 },
            new object[] { "05:00~06:00", 13980, 42, 0, 16, 8 },
            new object[] { "06:00~07:00", 13800, 40, 0, 14, 6 },
            new object[] { "07:00~08:00", 13920, 40, 0, 14, 6 },
            new object[] { "08:00~09:00", 14160, 55, 3, 16, 7 },
            new object[] { "09:00~10:00", 13800, 43, 0, 15, 8 },
            new object[] { "10:00~11:00", 14000, 40, 0, 20, 10 },   // 불량률 정확히 0.5 % — 한도와 같으면 정상
            new object[] { "11:00~12:00", 13440, 72, 6, 22, 9 },
            new object[] { "12:00~13:00", 13680, 76, 0, 22, 10 },
            new object[] { "13:00~14:00",  9480, 60, 12, 16, 8 },    // 진행 중(13:42)
        };

        private readonly List<int[]> _hours = new List<int[]>();
        private readonly List<string> _labels = new List<string>();
        private RunState _run;
        private bool _running = true;

        public SampleMainViewSource()
        {
            foreach (object[] h in SampleHours)
            {
                _labels.Add((string)h[0]);
                _hours.Add(new[] { (int)h[1], (int)h[2], (int)h[3], (int)h[4], (int)h[5] });
            }
            _run = new RunState(Order("WO-261130-021"), "EMP-41872", new DateTime(2026, 11, 30, 2, 30, 12));
        }

        private static WorkOrder Order(string code)
        {
            return new WorkOrder(code, "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 2000000, 10, 3, "REL");
        }

        public WorkOrder LookupOrder(string orderCode)
        {
            if (orderCode.EndsWith("-999")) return null;   // SAP에 없는 지시
            if (orderCode.EndsWith("-998"))                // 출고 전
                return new WorkOrder(orderCode, "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0351", 2000000, 10, 3, "CRTD");
            return Order(orderCode);
        }

        public RunState GetRun() { return _run; }

        public void StartRun(WorkOrder order, string workerBadge)
        {
            _run = new RunState(order, workerBadge, DateTime.Now);
            _hours.Clear();
            _labels.Clear();
        }

        public MachineState GetMachine()
        {
            int punched = 0;
            foreach (int[] h in _hours) punched += h[0];
            return new MachineState(punched, _running, 168, 14);   // 정상 240의 80 % 미만 14분째
        }

        public Dictionary<string, int> GetDefectCounts()
        {
            var counts = new Dictionary<string, int>();
            for (int d = 0; d < DefectCatalog.Codes.Length; d++)
            {
                int n = 0;
                foreach (int[] h in _hours) n += h[1 + d];
                counts[DefectCatalog.Codes[d]] = n;
            }
            return counts;
        }

        public IList<HourRow> GetHours()
        {
            var rows = new List<HourRow>();
            int cumulative = 0;
            for (int i = 0; i < _hours.Count; i++)
            {
                int[] h = _hours[i];
                int defects = h[1] + h[2] + h[3] + h[4];
                cumulative += h[0] - defects;
                rows.Insert(0, new HourRow(_labels[i], h[0] - defects, defects, h[2], cumulative));
            }
            return rows;
        }

        public void AddManualDefect(string code, int quantity, string reason, string workerBadge)
        {
            if (_hours.Count == 0) return;
            _hours[_hours.Count - 1][1 + Array.IndexOf(DefectCatalog.Codes, code)] += quantity;
        }

        public bool SaveResult(ResultRecord record) { return true; }

        public void EndRun() { _run = null; _hours.Clear(); _labels.Clear(); }
    }
}
