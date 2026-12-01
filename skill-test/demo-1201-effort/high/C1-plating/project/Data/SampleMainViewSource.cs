using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using APC.UI.Theming;
using PlatingLotTracker.Domain;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 시각은 2026-12-01 14:20:00에서 시작해 실제 시간만큼 흐른다(남은 시간이 줄어든다).
    /// 값은 서로 맞는다: SV = 전류 밀도 × 면적, 알람 이력·SAP 미전송·실적 조회가 도금조 현황과 같은 Lot를 가리킨다.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime BaseNow = new DateTime(2026, 12, 1, 14, 20, 0);
        private static readonly string[] Operators = { "김민수", "이서연", "박준호", "최영희", "정대현" };
        private static readonly string[][] Products =
        {
            new[] { "PCB-A110", "4층 메인보드 A" }, new[] { "PCB-B220", "6층 컨트롤러" }, new[] { "PCB-C305", "4층 전원 보드" },
            new[] { "PCB-D410", "8층 서버 보드" }, new[] { "PCB-E520", "6층 모듈 보드" }, new[] { "PCB-F600", "2층 LED 보드" },
        };
        private static readonly int[][] Sizes = { new[] { 510, 610 }, new[] { 510, 610 }, new[] { 400, 500 }, new[] { 340, 510 } };

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<string, SapLot> _lots = new Dictionary<string, SapLot>();
        private readonly TankRun[] _tanks = new TankRun[PlatingRules.TankCount];
        private readonly List<AlarmRecord> _alarms = new List<AlarmRecord>();
        private readonly List<UnsentRecord> _unsent = new List<UnsentRecord>();
        private readonly List<ResultRecord> _results = new List<ResultRecord>();

        public SampleMainViewSource()
        {
            AddLots();
            AddTanks();
            AddAlarms();
            _unsent.Add(new UnsentRecord("P26110004079", new DateTime(2026, 12, 1, 14, 15, 42)));
            _unsent.Add(new UnsentRecord("P26110004062", new DateTime(2026, 12, 1, 13, 20, 15)));
            AddResults();
        }

        public DateTime Now { get { return BaseNow + _clock.Elapsed; } }

        public IList<TankSnapshot> GetTanks()
        {
            var now = Now;
            return _tanks.Select(t => t.Snapshot(now)).ToList();
        }

        public SapLot FindLot(string lotNo)
        {
            SapLot lot;
            return _lots.TryGetValue(lotNo ?? "", out lot) ? lot : null;
        }

        public IList<AlarmRecord> GetAlarms() { return _alarms.OrderByDescending(a => a.At).ToList(); }

        public IList<UnsentRecord> GetUnsent() { return _unsent.ToList(); }

        public void StartPlating(int tank, string rack, IList<SapLot> lots, ChargeCheck plan)
        {
            var t = _tanks[tank - 1];
            var now = Now;
            t.Phase = TankPhase.Plating; t.Rack = rack; t.LotNos = lots.Select(l => l.LotNo).ToArray(); t.Spec = plan.Spec;
            t.Sv = plan.Sv; t.Pv = plan.Sv; t.Voltage = 3.40; t.StartedAt = now; t.DurationMin = plan.Minutes;
            t.CompletedAt = null; t.OutOfBandSince = null;
            t.Trend = new[] { (double)plan.Sv }; t.TrendLabels = new[] { now.ToString("HH:mm:ss"), "", now.ToString("HH:mm:ss") };
            _alarms.Add(new AlarmRecord(now, tank, StatusKind.Info, "투입 " + rack + " · " + string.Join(" ", t.LotNos) + " · SV " + plan.Sv + " A · " + plan.Minutes + "분"));
        }

        public void RemoveRack(int tank)
        {
            var t = _tanks[tank - 1];
            _alarms.Add(new AlarmRecord(Now, tank, StatusKind.Info, "랙 꺼냄 " + t.Rack));
            t.Clear();
        }

        public string FindForeman(string badge)
        {
            return badge == "EMP-00417" ? "이정호 반장" : badge == "EMP-00252" ? "박성철 반장" : null;
        }

        public void ForceEnd(int tank, string badge, string reason, string detail)
        {
            var t = _tanks[tank - 1];
            _alarms.Add(new AlarmRecord(Now, tank, StatusKind.Info, "강제 종료 " + t.Rack + " · " + reason + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + " · " + badge));
            t.Clear();
        }

        public IList<ResultRecord> SearchResults(ResultQuery q)
        {
            return _results.Where(r => r.StartedAt.Date >= q.From.Date && r.StartedAt.Date <= q.To.Date
                && (q.Tank == 0 || r.Tank == q.Tank)
                && (q.LotNo.Length == 0 || r.LotNo.IndexOf(q.LotNo, StringComparison.OrdinalIgnoreCase) >= 0)
                && (q.ProductCode.Length == 0 || r.ProductCode.IndexOf(q.ProductCode, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderByDescending(r => r.StartedAt).ToList();
        }

        private void AddLot(string lotNo, int product, int panels, int size, string spec, bool previousDone)
        {
            _lots[lotNo] = new SapLot(lotNo, Products[product][0], Products[product][1], panels, Sizes[size][0], Sizes[size][1], spec, 2, previousDone);
        }

        private void AddLots()
        {
            // 도금조 안의 Lot
            AddLot("P26110004101", 0, 6, 0, "C15", true);
            AddLot("P26110004096", 1, 7, 0, "C20", true);
            AddLot("P26110004088", 2, 6, 0, "C25", true);
            AddLot("P26110004079", 0, 6, 0, "C15", true);
            AddLot("P26110004092", 3, 10, 2, "C20", true);
            AddLot("P26110004110", 4, 4, 0, "C35", true);
            AddLot("P26110004083", 4, 5, 0, "C35", true);
            // 투입 대기 Lot (스캔해 볼 수 있는 값)
            AddLot("P26110004127", 0, 6, 0, "C20", true);
            AddLot("P26110004130", 1, 4, 0, "C20", true);
            AddLot("P26110004131", 2, 5, 0, "C25", true);
            AddLot("P26110004140", 5, 8, 0, "C20", false);
            AddLot("P26110004150", 5, 24, 3, "C15", true);
        }

        private void AddTanks()
        {
            _tanks[0] = Plating(1, "RK-041", "P26110004101", new DateTime(2026, 12, 1, 14, 2, 10), 745, 3.42, 24.8, 0);
            _tanks[1] = Plating(2, "RK-043", "P26110004096", new DateTime(2026, 12, 1, 13, 48, 30), 868, 3.65, 25.3, 0);
            _tanks[2] = Plating(3, "RK-044", "P26110004088", new DateTime(2026, 12, 1, 13, 58, 0), 760, 3.38, 26.1, 5);   // 14:19:18부터 ±5 % 밖
            _tanks[2].OutOfBandSince = new DateTime(2026, 12, 1, 14, 19, 18);
            _tanks[3] = Done(4, "RK-039", "P26110004079", new DateTime(2026, 12, 1, 13, 41, 40), 25.0);
            _tanks[4] = new TankRun(5) { Temp = 24.2 };
            _tanks[5] = Plating(6, "RK-046", "P26110004092", new DateTime(2026, 12, 1, 13, 50, 0), 840, 3.71, 29.1, 0);   // SV 800 → PV 840 = 정확히 +5.0 % (정상)
            _tanks[6] = Plating(7, "RK-048", "P26110004110", new DateTime(2026, 12, 1, 13, 30, 0), 618, 3.55, 28.0, 0);   // 온도 28.0 = 상한과 같음 (정상)
            _tanks[7] = Done(8, "RK-049", "P26110004083", new DateTime(2026, 12, 1, 13, 3, 30), 25.6);   // 완료 14:06:30, 10분 넘김
        }

        private TankRun Plating(int no, string rack, string lotNo, DateTime start, int pv, double volt, double temp, int outPoints)
        {
            var lot = _lots[lotNo];
            var spec = PlatingRules.FindSpec(lot.Spec);
            int sv = PlatingRules.CurrentSv(spec.DensityAsd, lot.AreaDm2);
            return new TankRun(no)
            {
                Phase = TankPhase.Plating, Rack = rack, LotNos = new[] { lotNo }, Spec = lot.Spec, Sv = sv, Pv = pv, Voltage = volt, Temp = temp,
                StartedAt = start, DurationMin = spec.Minutes, Trend = Trend(sv, pv, outPoints, no), TrendLabels = Labels(BaseNow),
            };
        }

        private TankRun Done(int no, string rack, string lotNo, DateTime start, double temp)
        {
            var lot = _lots[lotNo];
            var spec = PlatingRules.FindSpec(lot.Spec);
            int sv = PlatingRules.CurrentSv(spec.DensityAsd, lot.AreaDm2);
            var done = start.AddMinutes(spec.Minutes);
            return new TankRun(no)
            {
                Phase = TankPhase.Done, Rack = rack, LotNos = new[] { lotNo }, Spec = lot.Spec, Sv = sv, Temp = temp, StartedAt = start, DurationMin = spec.Minutes,
                CompletedAt = done, Trend = Trend(sv, sv, 0, no), TrendLabels = Labels(done),
            };
        }

        // 31점(10초 간격), 마지막 점 = 현재 PV. outPoints = 끝에서 ±5 % 밖인 점 수
        private static double[] Trend(int sv, int pv, int outPoints, int seed)
        {
            var v = new double[31];
            for (int i = 0; i < v.Length; i++)
            {
                int steps = v.Length - 1 - i;
                double noise = ((i * 7 + seed * 3) % 9 - 4) * sv * 0.001;
                double ramp = steps < 10 ? sv + (pv - sv) * (10 - steps) / 10.0 : sv;   // 끝 10점에서 현재 PV로 접근
                v[i] = steps < outPoints ? pv + steps * sv * 0.002 : ramp + noise;
            }
            v[v.Length - 1] = pv;
            return v;
        }

        private static string[] Labels(DateTime end)
        {
            return new[] { end.AddMinutes(-5).ToString("HH:mm:ss"), end.AddSeconds(-150).ToString("HH:mm:ss"), end.ToString("HH:mm:ss") };
        }

        private void AddAlarms()
        {
            Func<int, int, int, DateTime> at = (h, m, s) => new DateTime(2026, 12, 1, h, m, s);
            _alarms.Add(new AlarmRecord(at(14, 19, 48), 3, StatusKind.Alarm, "전류 이탈 760 A (SV 821 A 대비 -7.4 %)"));
            _alarms.Add(new AlarmRecord(at(14, 16, 31), 8, StatusKind.Warn, "과도금 경고 · 랙 꺼냄 10분 경과"));
            _alarms.Add(new AlarmRecord(at(14, 15, 42), 4, StatusKind.Warn, "SAP 전송 실패 · P26110004079"));
            _alarms.Add(new AlarmRecord(at(14, 12, 5), 6, StatusKind.Warn, "온도 상한 초과 28.4 ℃ (상한 28.0)"));
            _alarms.Add(new AlarmRecord(at(14, 2, 10), 1, StatusKind.Info, "투입 RK-041 · P26110004101 · SV 747 A · 34분"));
            _alarms.Add(new AlarmRecord(at(13, 58, 0), 3, StatusKind.Info, "투입 RK-044 · P26110004088 · SV 821 A · 51분"));
            _alarms.Add(new AlarmRecord(at(13, 56, 2), 2, StatusKind.Run, "전류 정상 복귀 868 A"));
            _alarms.Add(new AlarmRecord(at(13, 55, 10), 2, StatusKind.Alarm, "전류 이탈 820 A (SV 871 A 대비 -5.9 %)"));
            _alarms.Add(new AlarmRecord(at(13, 50, 0), 6, StatusKind.Info, "투입 RK-046 · P26110004092 · SV 800 A · 45분"));
            _alarms.Add(new AlarmRecord(at(13, 44, 50), 5, StatusKind.Info, "강제 종료 RK-037 · 설비 이상 · EMP-00417"));
            _alarms.Add(new AlarmRecord(at(13, 43, 40), 5, StatusKind.Alarm, "전류 이탈 612 A (SV 700 A 대비 -12.6 %)"));
            _alarms.Add(new AlarmRecord(at(13, 20, 15), 3, StatusKind.Warn, "SAP 전송 실패 · P26110004062"));
        }

        private void AddResults()
        {
            var specs = new[] { "C15", "C20", "C25" };
            var lastEnd = new DateTime(2026, 12, 1, 13, 20, 15);
            for (int i = 0; i < 33; i++)
            {
                int tank = i == 0 ? 3 : (i * 3) % 8 + 1;
                var spec = PlatingRules.FindSpec(tank >= 7 && i % 3 == 0 ? "C35" : specs[(i * 5) % 3]);
                var size = Sizes[(i * 3) % Sizes.Length];
                int panels = 4 + (i * 7) % 5;
                decimal area;
                int sv;
                do
                {
                    area = PlatingRules.AreaDm2(size[0], size[1], 2, panels);
                    sv = PlatingRules.CurrentSv(spec.DensityAsd, area);
                } while (sv > PlatingRules.RectifierRatingA && --panels > 0);
                bool alarm = i % 7 == 3 || i % 11 == 5;
                int pv = sv + (int)Math.Round(sv * ((i * 13 % 9 - 4) * 0.004 + (alarm ? -0.03 : 0)));
                var end = lastEnd.AddMinutes(-(i * 280 + i * 37 % 41)).AddSeconds(i * 29 % 60);
                var start = end.AddMinutes(-spec.Minutes).AddSeconds(-(i * 17 % 40));
                var product = Products[(i * 5 + 1) % Products.Length];
                _results.Add(new ResultRecord(tank, "RK-" + (30 + i * 11 % 40).ToString("000"), "P2611" + (4062 - i).ToString("0000000"), product[0], panels, spec.Name,
                    area, sv, pv, start, end, alarm, Operators[i % Operators.Length]));
            }
        }

        /// <summary>샘플 도금조 한 곳(가변). 화면에는 불변 TankSnapshot으로만 나간다.</summary>
        private sealed class TankRun
        {
            public readonly int Number;
            public TankPhase Phase;
            public string Rack = "", Spec = "";
            public string[] LotNos = new string[0];
            public int Sv, DurationMin;
            public int? Pv;
            public double? Voltage, Temp;
            public DateTime? StartedAt, CompletedAt, OutOfBandSince;
            public double[] Trend = new double[0];
            public string[] TrendLabels = new string[0];

            public TankRun(int number) { Number = number; }

            public void Clear()
            {
                Phase = TankPhase.Idle; Rack = ""; Spec = ""; LotNos = new string[0]; Sv = 0; Pv = null; Voltage = null; StartedAt = null; DurationMin = 0;
                CompletedAt = null; OutOfBandSince = null; Trend = new double[0]; TrendLabels = new string[0];
            }

            public TankSnapshot Snapshot(DateTime now)
            {
                if (Phase == TankPhase.Plating && StartedAt.HasValue && now >= StartedAt.Value.AddMinutes(DurationMin))
                {
                    Phase = TankPhase.Done;
                    CompletedAt = StartedAt.Value.AddMinutes(DurationMin);
                    Pv = null; Voltage = null; OutOfBandSince = null;
                }
                bool live = Phase == TankPhase.Plating;
                return new TankSnapshot(Number, Phase, Rack, LotNos, Spec, Sv, live ? Pv : null, live ? Voltage : null, Temp, StartedAt, DurationMin, CompletedAt, OutOfBandSince,
                    Trend, TrendLabels);
            }
        }
    }
}
