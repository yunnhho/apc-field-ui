using System;
using System.Collections.Generic;
using System.Linq;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 값은 서로 맞춘다(SV = 밀도 × 면적, 알람 이력 = 도금조 현황).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 1, 14, 33, 40);

        private static readonly LotInfo[] Lots =
        {
            new LotInfo("P26110004127", "PC-A3120", "4L 메인보드", 6, 510, 610, "C15", 2, true),
            new LotInfo("P26110004131", "PC-B2210", "2L 전원보드", 6, 410, 510, "C20", 2, true),
            new LotInfo("P26110004133", "PC-B2210", "2L 전원보드", 4, 410, 510, "C20", 2, true),
            new LotInfo("P26110004136", "PC-C4050", "6L 제어보드", 5, 510, 610, "C25", 2, true),
            new LotInfo("P26110004141", "PC-A3120", "4L 메인보드", 8, 510, 610, "C20", 2, true),
            new LotInfo("P26110004142", "PC-D7001", "8L 서버보드", 4, 510, 610, "C35", 2, true),
            new LotInfo("P26110004144", "PC-E1100", "2L 센서보드", 8, 500, 500, "C20", 2, true),
            new LotInfo("P26110004098", "PC-A3120", "4L 메인보드", 3, 510, 610, "C15", 2, true),
            // 투입 대기 샘플과 투입 불가 확인용
            new LotInfo("P26110004150", "PC-A3120", "4L 메인보드", 4, 510, 610, "C20", 2, true),
            new LotInfo("P26110004152", "PC-A3120", "4L 메인보드", 3, 510, 610, "C20", 2, true),
            new LotInfo("P26110004160", "PC-C4050", "6L 제어보드", 5, 510, 610, "C25", 2, true),
            new LotInfo("P26110004161", "PC-D7001", "8L 서버보드", 4, 510, 610, "C35", 2, true),
            new LotInfo("P26110004162", "PC-A3120", "4L 메인보드", 4, 510, 610, "C20", 2, false),
        };

        private static readonly string[] Operators = { "김민수", "이서연", "박준호", "최지원" };

        private readonly List<TankSnapshot> _tanks;
        private readonly List<AlarmEntry> _alarms;
        private readonly List<UnsentEntry> _unsent;
        private readonly List<PlatingResult> _results;

        public SampleMainViewSource()
        {
            _tanks = new List<TankSnapshot>
            {
                Plating(1, "RK-009", 747, 748, 8.42, 25.1, 760, 0, "P26110004127"),
                Plating(2, "RK-014", 836, 833, 7.95, 24.6, 1865, 0, "P26110004131", "P26110004133"),
                Plating(3, "RK-003", 684, 683, 9.10, 29.0, 1212, 0, "P26110004136"),
                Plating(4, "RK-017", 996, 1058, 10.35, 25.8, 348, 41, "P26110004141"),
                TankSnapshot.Empty(5, 24.0),
                new TankSnapshot(6, TankPhase.Done, "RK-006", Find("P26110004098"), 373, null, null, 24.2, 0, 0, 748),
                Plating(7, "RK-011", 622, 590, 8.76, 25.4, 2690, 18, "P26110004142"),
                Plating(8, "RK-020", 800, 840, 8.05, 28.0, 1350, 0, "P26110004144"),
            };
            _alarms = new List<AlarmEntry>
            {
                new AlarmEntry(Now.AddSeconds(-81), "4조", StatusKind.Alarm, "전류 편차 +6.2 % (SV 996 A)"),
                new AlarmEntry(Now.AddSeconds(-147), "6조", StatusKind.Warn, "과도금 · 완료 후 10분 경과"),
                new AlarmEntry(Now.AddMinutes(-14).AddSeconds(-12), "3조", StatusKind.Warn, "온도 상한 초과 29.0 ℃ (상한 28.0)"),
                new AlarmEntry(Now.AddMinutes(-41).AddSeconds(-3), "7조", StatusKind.Run, "온도 정상 복귀 25.4 ℃"),
                new AlarmEntry(Now.AddMinutes(-46).AddSeconds(-37), "7조", StatusKind.Warn, "온도 하한 미달 21.6 ℃ (하한 22.0)"),
                new AlarmEntry(Now.AddMinutes(-57).AddSeconds(-22), "2조", StatusKind.Run, "전류 정상 복귀 (편차 -3.1 %)"),
                new AlarmEntry(Now.AddMinutes(-58).AddSeconds(-38), "2조", StatusKind.Alarm, "전류 편차 -5.4 % (SV 702 A)"),
                new AlarmEntry(Now.AddMinutes(-80).AddSeconds(-9), "5조", StatusKind.Info, "강제 종료 · 설비 이상 (반장 이정훈)"),
            };
            _unsent = new List<UnsentEntry>
            {
                new UnsentEntry("P26110004052", new DateTime(2026, 12, 1, 13, 29, 40)),
                new UnsentEntry("P26110004054", new DateTime(2026, 12, 1, 13, 29, 40)),
            };
            _results = BuildResults();
        }

        public IList<TankSnapshot> GetTanks() { return _tanks.ToList(); }
        public IList<AlarmEntry> GetAlarms() { return _alarms.ToList(); }
        public IList<UnsentEntry> GetUnsent() { return _unsent.ToList(); }

        public LotInfo FindLot(string lotNo) { return Lots.FirstOrDefault(l => l.LotNo == lotNo); }

        public string FindForemanName(string empNo)
        {
            return empNo == "EMP-10027" ? "이정훈" : empNo == "EMP-10005" ? "정수민" : null;
        }

        public void StartPlating(int tank, string rackNo, IList<LotInfo> lots, int currentSvA, int minutes)
        {
            var old = _tanks[tank - 1];
            _tanks[tank - 1] = new TankSnapshot(tank, TankPhase.Plating, rackNo, lots, currentSvA, currentSvA, 8.50, old.TempC, minutes * 60, 0, 0);
        }

        public void ForceEnd(int tank, string foremanEmpNo, string reason)
        {
            var old = _tanks[tank - 1];
            _tanks[tank - 1] = TankSnapshot.Empty(tank, old.TempC);
            _alarms.Insert(0, new AlarmEntry(Now, tank + "조", StatusKind.Info, "강제 종료 · " + reason + " (반장 " + FindForemanName(foremanEmpNo) + ")"));
        }

        public IList<PlatingResult> SearchResults(DateTime fromDate, DateTime toDate, int tank, string lotNo, string productCode)
        {
            return _results.Where(r => r.Start.Date >= fromDate.Date && r.Start.Date <= toDate.Date
                && (tank == 0 || r.Tank == tank)
                && (string.IsNullOrEmpty(lotNo) || r.LotNo.IndexOf(lotNo, StringComparison.OrdinalIgnoreCase) >= 0)
                && (string.IsNullOrEmpty(productCode) || r.ProductCode.IndexOf(productCode, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        }

        private static IList<LotInfo> Find(params string[] lotNos)
        {
            return lotNos.Select(n => Lots.First(l => l.LotNo == n)).ToList();
        }

        private static TankSnapshot Plating(int no, string rack, int sv, int pv, double volt, double temp, int remaining, int outSec, params string[] lotNos)
        {
            return new TankSnapshot(no, TankPhase.Plating, rack, Find(lotNos), sv, pv, volt, temp, remaining, outSec, 0);
        }

        // 제품: 코드, 사양, 가로, 세로, 최대 판넬 수(정류기 정격 안에서)
        private static readonly object[][] Products =
        {
            new object[] { "PC-A3120", "C20", 510, 610, 8 },
            new object[] { "PC-B2210", "C15", 410, 510, 8 },
            new object[] { "PC-C4050", "C25", 510, 610, 7 },
            new object[] { "PC-D7001", "C35", 510, 610, 6 },
            new object[] { "PC-E1100", "C20", 500, 500, 8 },
        };

        private static List<PlatingResult> BuildResults()
        {
            var list = new List<PlatingResult>();
            var at = Now.AddMinutes(-52);
            for (int i = 0; i < 33; i++, at = at.AddMinutes(-(61 + i * 7 % 43)))
            {
                var p = Products[i * 3 % Products.Length];
                string spec = (string)p[1];
                int w = (int)p[2], h = (int)p[3], maxPanels = (int)p[4];
                int panels = 3 + i * 5 % (maxPanels - 2);
                double area = (long)w * h * 2 * panels / 10000.0;
                var cond = PlatingRules.ConditionFor(spec);
                int sv = PlatingRules.CurrentSv(spec, area);
                int pv = sv + (i * 7 % 11 - 5) * sv / 200;
                bool alarm = i % 6 == 2;
                bool forced = i == 9;
                int tank = spec == "C35" ? 7 + i % 2 : 1 + i * 3 % 8;
                var start = at;
                var end = start.AddMinutes(forced ? 18 : cond.Minutes).AddSeconds(5 + i * 13 % 50);
                list.Add(new PlatingResult(tank, "RK-" + (1 + i * 7 % 24).ToString("000"), "P2611" + (3900 + i * 2).ToString("0000000"),
                    (string)p[0], panels, spec, area, sv, pv, start, end, alarm || forced, Operators[i % Operators.Length]));
            }
            return list;
        }
    }
}
