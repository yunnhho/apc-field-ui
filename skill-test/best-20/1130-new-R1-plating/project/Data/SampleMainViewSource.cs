using System;
using System.Collections.Generic;
using System.Linq;

namespace PlatingLotTracker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 면적·전류 SV·시간은 PlatingRules/마스터로 계산해 화면 값과 항상 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 14, 52, 0);
        private const string SampleOperator = "EMP-20418";

        private static readonly PlatingSpec[] Specs =
        {
            new PlatingSpec("C15", 15, 2.0, 34, 1),
            new PlatingSpec("C20", 20, 2.0, 45, 1),
            new PlatingSpec("C25", 25, 2.2, 51, 1),
            new PlatingSpec("C35", 35, 2.5, 63, 7),
        };

        private static readonly LotInfo[] Lots =
        {
            new LotInfo("P26110004127", "HDI-6L-A2041", "6층 HDI 메인보드 A2041", 8, 510, 610, "C20", 2, true),   // 요구사항서 예
            new LotInfo("P26110004133", "MLB-8L-B1107", "8층 서버 메인보드 B1107", 6, 460, 540, "C25", 2, true),
            new LotInfo("P26110003990", "SNS-4L-D4402", "4층 센서 보드 D4402", 6, 500, 500, "C15", 2, true),
            new LotInfo("P26110004075", "HDI-6L-A1930", "6층 HDI 카메라 A1930", 10, 340, 420, "C20", 2, true),
            new LotInfo("P26110004071", "MLB-8L-B2218", "8층 통신 보드 B2218", 6, 400, 500, "C25", 2, true),
            new LotInfo("P26110004096", "HDI-6L-A2190", "6층 HDI 태블릿 A2190", 8, 360, 480, "C20", 2, true),
            new LotInfo("P26110004098", "HDI-6L-A2205", "6층 HDI 웨어러블 A2205", 6, 300, 400, "C20", 2, true),
            new LotInfo("P26110004102", "RF-4L-C3302", "4층 RF 모듈 C3302", 9, 400, 520, "C20", 2, true),
            new LotInfo("P26110004062", "BPL-12L-E7003", "12층 백플레인 E7003", 4, 510, 610, "C35", 2, true),
            new LotInfo("P26110004140", "PWR-4L-D5510", "4층 전원 모듈 D5510", 12, 330, 410, "C20", 2, true),
            new LotInfo("P26110004151", "MLB-8L-B1301", "8층 스토리지 보드 B1301", 8, 400, 450, "C25", 2, true),
            new LotInfo("P26110004160", "SNS-4L-D4410", "4층 센서 보드 D4410", 4, 500, 500, "C15", 2, false),   // 전공정 미완료
        };

        // 7조 수온 30.4 ℃ = 신규 투입 불가(상한 30.0 초과) 샘플
        private readonly List<TankInfo> _tanks;
        private readonly List<PlatingRecord> _records = new List<PlatingRecord>();

        public SampleMainViewSource()
        {
            _tanks = new List<TankInfo>
            {
                // 1조: 전류 PV가 SV +5.0 %(경계, 정상)
                Running(1, "RK-004", new[] { Lot("P26110003990") }, 630.0, 4.31, 24.8, 17 * 60 + 20, 0),
                // 2조: 수온 28.0 ℃(경계, 정상)
                Running(2, "RK-009", new[] { Lot("P26110004075") }, 572.4, 4.12, 28.0, 31 * 60 + 5, 0),
                // 3조: 전류 +6.3 %가 47초 이어짐 → 알람
                Running(3, "RK-012", new[] { Lot("P26110004071") }, 561.3, 4.78, 25.1, 22 * 60 + 10, 47),
                new TankInfo(4, "", null, double.NaN, double.NaN, double.NaN, 24.6, 0, 0, false, 0, 0),
                // 5조: 수온 28.6 ℃ → 경고(투입은 가능), 한 랙에 2 Lot
                Running(5, "RK-015", new[] { Lot("P26110004096"), Lot("P26110004098") }, 849.2, 4.95, 28.6, 5 * 60 + 40, 0),
                // 6조: 타이머 완료 후 11분 → 과도금 경고
                Finished(6, "RK-021", new[] { Lot("P26110004102") }, 24.9, 11),
                new TankInfo(7, "", null, double.NaN, double.NaN, double.NaN, 30.4, 0, 0, false, 0, 0),
                Running(8, "RK-023", new[] { Lot("P26110004062") }, 621.8, 4.66, 26.2, 40 * 60, 0),
            };
            BuildRecords();
        }

        public int UnsentCount { get { return 2; } }
        public string UnsentDetail { get { return "재시도 3회 실패 · 마지막 14:48:12"; } }

        public IList<AlarmRecord> GetAlarms()
        {
            var d = new DateTime(2026, 11, 30);
            return new List<AlarmRecord>
            {
                new AlarmRecord(d.AddHours(14).AddMinutes(51).AddSeconds(43), null, 3, "전류 이탈", "+6.3 %", true),
                new AlarmRecord(d.AddHours(14).AddMinutes(42).AddSeconds(4), null, 6, "과도금", "완료 후 11분", false),
                new AlarmRecord(d.AddHours(14).AddMinutes(23).AddSeconds(5), null, 5, "온도 상한 초과", "28.6 ℃", false),
                new AlarmRecord(d.AddHours(14).AddMinutes(9).AddSeconds(37), null, 7, "온도 상한 초과", "30.4 ℃", false),
                new AlarmRecord(d.AddHours(13).AddMinutes(12).AddSeconds(8), d.AddHours(13).AddMinutes(12).AddSeconds(41), 8, "전류 이탈", "-5.6 %", true),
                new AlarmRecord(d.AddHours(11).AddMinutes(47).AddSeconds(20), d.AddHours(12).AddMinutes(5).AddSeconds(44), 1, "온도 하한 미만", "21.6 ℃", false),
                new AlarmRecord(d.AddHours(9).AddMinutes(31).AddSeconds(52), d.AddHours(9).AddMinutes(33).AddSeconds(9), 4, "전류 이탈", "+8.1 %", true),
            };
        }

        public IList<TankInfo> GetTanks() { return _tanks.ToArray(); }

        public PlatingSpec GetSpec(string cuSpec) { return Specs.FirstOrDefault(s => s.CuSpec == cuSpec); }

        public LotInfo FindLot(string lotNo) { return Lots.FirstOrDefault(l => l.LotNo == lotNo); }

        public int FindRunningTank(string lotNo)
        {
            foreach (var t in _tanks) if (t.Lots.Any(l => l.LotNo == lotNo)) return t.TankNo;
            return 0;
        }

        public void StartPlating(int tankNo, string rack, IList<LotInfo> lots, int currentSv, int timerSeconds, string operatorEmpNo)
        {
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = new TankInfo(tankNo, rack, lots.ToArray(), currentSv, currentSv, 4.50, old.TempPv, timerSeconds, 0, false, 0, 0);
        }

        public void CompleteRack(int tankNo)
        {
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = new TankInfo(tankNo, "", null, double.NaN, double.NaN, double.NaN, old.TempPv, 0, 0, false, 0, 0);
        }

        public bool HasForemanAuthority(string empNo) { return empNo == "EMP-10231" || empNo == "EMP-10377"; }   // 샘플: 반장 권한 사번 2개

        public void ForceStop(int tankNo, string foremanEmpNo, string reason) { CompleteRack(tankNo); }

        public IList<PlatingRecord> QueryRecords(DateTime from, DateTime to, int tankNo, string lotNo, string matnr)
        {
            return _records.Where(r => r.Start >= from && r.Start <= to
                && (tankNo == 0 || r.TankNo == tankNo)
                && (string.IsNullOrEmpty(lotNo) || r.LotNo.IndexOf(lotNo, StringComparison.OrdinalIgnoreCase) >= 0)
                && (string.IsNullOrEmpty(matnr) || r.Matnr.IndexOf(matnr, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        }

        private static LotInfo Lot(string lotNo) { return Lots.First(l => l.LotNo == lotNo); }

        private static void Plan(LotInfo[] lots, out int sv, out int seconds, out string spec)
        {
            var s = Specs.First(x => x.CuSpec == lots[0].CuSpec);
            sv = PlatingRules.CurrentSv(s, lots.Sum(l => PlatingRules.Area(l)));
            seconds = s.Minutes * 60;
            spec = s.CuSpec;
        }

        private static TankInfo Running(int no, string rack, LotInfo[] lots, double pv, double volt, double temp, int elapsed, int devSec)
        {
            int sv, sec; string spec;
            Plan(lots, out sv, out sec, out spec);
            return new TankInfo(no, rack, lots, sv, pv, volt, temp, sec, elapsed, false, 0, devSec);
        }

        private static TankInfo Finished(int no, string rack, LotInfo[] lots, double temp, int minutesSince)
        {
            int sv, sec; string spec;
            Plan(lots, out sv, out sec, out spec);
            return new TankInfo(no, rack, lots, sv, double.NaN, double.NaN, temp, sec, sec, true, minutesSince, 0);
        }

        // 최근 3일치 실적(서로 다른 조·Lot·간격). 알람이 있었던 건 일부.
        private void BuildRecords()
        {
            var at = SampleNow.AddMinutes(-23);
            for (int i = 0; i < 33; i++)
            {
                var lot = Lots[(i * 5 + 2) % (Lots.Length - 1)];
                var spec = Specs.First(s => s.CuSpec == lot.CuSpec);
                int tank = spec.FirstTank > 1 ? 7 + i % 2 : 1 + (i * 3 + 1) % 8;
                double area = PlatingRules.Area(lot);
                int sv = PlatingRules.CurrentSv(spec, area);
                bool alarm = i % 7 == 3;
                double pvAvg = Math.Round(sv * (alarm ? 1.043 : 0.996 + (i % 5) * 0.002), 1);
                int minutes = spec.Minutes + (i % 4 == 0 ? 1 : 0);
                var end = at.AddSeconds(i * 7 % 50);
                _records.Add(new PlatingRecord(tank, "RK-" + (3 + i * 11 % 40).ToString("000"), lot.LotNo, lot.Matnr, lot.PanelQty, lot.CuSpec, area, sv,
                    pvAvg, end.AddMinutes(-minutes), end, minutes, alarm, i % 3 == 1 ? "EMP-20533" : i % 3 == 2 ? "EMP-20871" : SampleOperator));
                at = at.AddMinutes(-(37 + i * 13 % 41));
            }
        }
    }
}
