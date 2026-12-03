using System;
using System.Collections.Generic;

namespace CrimpCellOps.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. runningSample = true면 06:10에 시작한 WO-yyMMdd-002가 진행 중이다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string RunningProduct = "도어 하네스 FR-LH";
        private static readonly string[] Products = { RunningProduct, "도어 하네스 FR-RH", "시트 하네스 RR", "엔진룸 하네스 EG-2" };
        private static readonly string[] Operators = { "EMP-10231", "EMP-10244", "EMP-10318", "EMP-10407" };
        // 하루 4건의 시작 시각(시, 분)과 작업 길이(분)
        private static readonly int[][] DaySchedule = { new[] { 0, 20, 320 }, new[] { 6, 10, 310 }, new[] { 11, 50, 315 }, new[] { 17, 35, 335 } };
        // 압착 높이 기준 1.200에서의 차이(0.001 mm). 1.230·1.170은 경계(OK), 1.236·1.164는 NG
        private static readonly int[] HeightOffsets =
        {
            4, -6, 12, 0, -9, 15, -3, 7, -14, 2, 30, -8, 5, -12, 36, -1, 18, -22, 6, -4,
            11, -30, 3, -7, -36, -2, 8, -11, 1, 10
        };
        private static readonly int[] SampleGood = { 312, 905, 884, 921, 867, 702, 889, 874, 931, 856, 908, 744, 893, 915, 826, 921, 997 };
        private static readonly int[] SampleBad = { 0, 2, 1, 4, 0, 1, 2, 0, 4, 2, 0, 1, 1, 1, 3, 2, 3 };
        private static readonly Dictionary<string, int> ApplicatorHits = new Dictionary<string, int>
        {
            { "AP-014", 312450 }, { "AP-021", 503870 }, { "AP-009", 463200 }
        };

        private static DateTime RunningStart { get { return DateTime.Today.AddHours(-2); } }
        private readonly Dictionary<string, WorkOrder> _orders = new Dictionary<string, WorkOrder>();
        private readonly List<HourlyRow> _hourly = new List<HourlyRow>();
        private readonly List<HeightReading> _heights = new List<HeightReading>();
        private WorkOrder _running;
        private DateTime _startedAt;
        private bool _defectRegisteredAfterStreak;

        public SampleMainViewSource() : this(false) { }

        public SampleMainViewSource(bool runningSample)
        {
            string day = DateTime.Today.ToString("yyMMdd");
            AddOrder(DateTime.Today.AddDays(-1).ToString("yyMMdd"), 2, RunningProduct, "AVSS0.5", "7116-4152", 20000, "AP-014");
            AddOrder(day, 3, "시트 하네스 RR", "AVSS0.75", "7114-2350", 8000, "AP-021");
            AddOrder(day, 4, "엔진룸 하네스 EG-2", "AVSS1.25", "7123-6020", 6000, "AP-009");
            AddOrder(day, 5, "도어 하네스 FR-RH", "AVSS0.5", "7116-4152", 10000, "AP-014");
            if (runningSample) LoadRunningSample(day);
        }

        private void AddOrder(string day, int n, string product, string wire, string terminal, int target, string applicator)
        {
            string no = "WO-" + day + "-" + n.ToString("000");
            _orders[no] = new WorkOrder(no, product, wire, terminal, target, applicator);
        }

        private void LoadRunningSample(string day)
        {
            _running = _orders["WO-" + DateTime.Today.AddDays(-1).ToString("yyMMdd") + "-002"];
            _startedAt = RunningStart.AddMinutes(10).AddSeconds(40);
            DateTime hour = RunningStart;
            for (int i = 0; i < SampleGood.Length; i++) _hourly.Add(new HourlyRow(hour.AddHours(i), SampleGood[i], SampleBad[i]));
            DateTime last = DateTime.Today.AddHours(14).AddMinutes(35).AddSeconds(10);
            for (int i = 0; i < HeightOffsets.Length; i++)
                _heights.Add(new HeightReading(last.AddSeconds(-10 * (HeightOffsets.Length - 1 - i)), CrimpRules.HeightNominal + HeightOffsets[i] / 1000m));
        }

        public WorkOrder FindOrder(string orderNo)
        {
            WorkOrder order;
            return _orders.TryGetValue(orderNo, out order) ? order : null;
        }

        public int GetApplicatorHits(string applicatorId)
        {
            int hits;
            return ApplicatorHits.TryGetValue(applicatorId, out hits) ? hits : -1;
        }

        public WorkSnapshot GetCurrent()
        {
            if (_running == null) return null;
            int good = 0, bad = 0;
            foreach (var h in _hourly) { good += h.Good; bad += h.Bad; }
            return new WorkSnapshot(_running.OrderNo, _running.Product, _running.TargetQty, good, bad, _startedAt,
                _running.ApplicatorId, GetApplicatorHits(_running.ApplicatorId));
        }

        public void StartWork(WorkOrder order, string operatorId)
        {
            _running = order;
            _startedAt = DateTime.Now;
            _hourly.Clear();
            _heights.Clear();
            _defectRegisteredAfterStreak = false;
            _hourly.Add(new HourlyRow(HourStart(_startedAt), 0, 0));
        }

        public IList<HeightReading> GetRecentHeights() { return new List<HeightReading>(_heights); }

        public IList<HourlyRow> GetHourly() { return new List<HourlyRow>(_hourly); }

        public bool DefectRegistrationRequired
        {
            get { return CrimpRules.TrailingNgCount(_heights) >= CrimpRules.NgStreakLimit && !_defectRegisteredAfterStreak; }
        }

        public void RegisterDefect(string defectType, int quantity, string operatorId)
        {
            if (_hourly.Count == 0) return;
            HourlyRow last = _hourly[_hourly.Count - 1];
            _hourly[_hourly.Count - 1] = new HourlyRow(last.HourStart, last.Good, last.Bad + quantity);
            _defectRegisteredAfterStreak = true;
        }

        public void EndWork(string operatorId, string foremanId)
        {
            _running = null;
            _hourly.Clear();
            _heights.Clear();
        }

        public IList<string> GetProducts() { return new List<string>(Products); }

        public IList<HistoryRow> SearchHistory(DateTime fromDate, DateTime toDate, string product)
        {
            var rows = new List<HistoryRow>();
            for (DateTime d = toDate.Date; d >= fromDate.Date; d = d.AddDays(-1))
            {
                int dayIndex = (int)(DateTime.Today - d).TotalDays;
                for (int n = DaySchedule.Length; n >= 1; n--)
                {
                    int[] s = DaySchedule[n - 1];
                    DateTime start = d.AddHours(s[0]).AddMinutes(s[1] + (dayIndex * 7 + n * 3) % 9);
                    DateTime end = start.AddMinutes(s[2] + (dayIndex * 11 + n) % 17).AddSeconds((dayIndex * 13 + n * 29) % 60);
                    if (end > RunningStart.AddMinutes(10)) continue;   // 진행 중 지시와 겹치는 시간은 아직 이력이 아니다
                    int seed = dayIndex * 4 + n;
                    string name = Products[seed % Products.Length];
                    if (product != null && product != name) continue;
                    int good = 9000 + seed * 733 % 3000, bad = seed * 17 % 28;
                    if (seed % 11 == 3) { good = 9970; bad = 30; }          // 불량률 0.3 % 정확히(한도와 같음 = 정상)
                    else if (seed % 7 == 5) bad = 60 + seed % 5;            // 한도 초과
                    rows.Add(new HistoryRow("WO-" + d.ToString("yyMMdd") + "-" + n.ToString("000"), name, start, end, good, bad, Operators[seed % Operators.Length]));
                }
            }
            return rows;
        }

        private static DateTime HourStart(DateTime t) { return t.Date.AddHours(t.Hour); }
    }
}
