using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 판정 규칙은 PlatingRules를 그대로 쓴다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int PanelWidthMm = 510, PanelHeightMm = 610;
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 2, 14, 52, 30);

        private readonly Dictionary<string, LotInfo> _lots = new Dictionary<string, LotInfo>();
        private readonly List<TankInfo> _tanks = new List<TankInfo>();
        private readonly List<AlarmEntry> _alarms = new List<AlarmEntry>();
        private readonly List<UnsentEntry> _unsent = new List<UnsentEntry>();
        private readonly List<PlatingRecord> _records = new List<PlatingRecord>();

        public SampleMainViewSource()
        {
            AddLots();
            AddTanks();
            AddAlarms();
            AddRecords();
            _unsent.Add(new UnsentEntry("P26110004071", 2, SampleNow.AddMinutes(-43).AddSeconds(-18)));
            _unsent.Add(new UnsentEntry("P26110004075", 3, SampleNow.AddMinutes(-21).AddSeconds(-50)));
        }

        public DateTime Now { get { return SampleNow; } }
        public IList<TankInfo> GetTanks() { return new List<TankInfo>(_tanks); }
        public IList<AlarmEntry> GetRecentAlarms() { return new List<AlarmEntry>(_alarms); }
        public IList<UnsentEntry> GetUnsent() { return new List<UnsentEntry>(_unsent); }

        public LotInfo FindLot(string lotCode)
        {
            LotInfo lot;
            return _lots.TryGetValue(lotCode, out lot) ? lot : null;
        }

        public int FindTankOfLot(string lotCode)
        {
            foreach (var t in _tanks)
                foreach (var l in t.Lots)
                    if (l.Code == lotCode && t.State != TankState.Idle) return t.Number;
            return 0;
        }

        public void StartPlating(int tankNumber, string rackCode, IList<LotInfo> lots)
        {
            string spec = lots[0].CopperSpec;
            int sv = PlatingRules.CurrentSv(spec, PlatingRules.AreaDm2(lots));
            var old = _tanks[tankNumber - 1];
            _tanks[tankNumber - 1] = new TankInfo(tankNumber, TankState.Plating, rackCode, lots, sv, sv * 0.99, 3.40,
                old.Temperature, SampleNow, null, 0);
            _alarms.Insert(0, new AlarmEntry(SampleNow, tankNumber, StatusKind.Info,
                "투입 " + rackCode + " · 전류 SV " + sv.ToString("#,0") + " A · " + PlatingRules.ConditionFor(spec).Minutes + "분"));
        }

        public bool IsForeman(string badgeCode) { return badgeCode == "EMP-00123" || badgeCode == "EMP-00457"; }

        public void ForceStop(int tankNumber, string badgeCode, string reason, string detail)
        {
            var old = _tanks[tankNumber - 1];
            _tanks[tankNumber - 1] = new TankInfo(tankNumber, TankState.Idle, "", null, 0, double.NaN, double.NaN,
                old.Temperature, null, null, 0);
            _alarms.Insert(0, new AlarmEntry(SampleNow, tankNumber, StatusKind.Warn,
                "강제 종료 " + old.RackCode + " · " + reason + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")")));
        }

        public IList<PlatingRecord> SearchRecords(DateTime from, DateTime to, int tankNumber, string lotNo, string productCode)
        {
            var result = new List<PlatingRecord>();
            foreach (var r in _records)
            {
                if (r.Start.Date < from.Date || r.Start.Date > to.Date) continue;
                if (tankNumber > 0 && r.Tank != tankNumber) continue;
                if (!string.IsNullOrEmpty(lotNo) && r.LotCode.IndexOf(lotNo, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!string.IsNullOrEmpty(productCode) && r.ProductCode.IndexOf(productCode, StringComparison.OrdinalIgnoreCase) < 0) continue;
                result.Add(r);
            }
            return result;
        }

        private void AddLot(string code, string product, string name, int panels, string spec, bool pre)
        {
            _lots[code] = new LotInfo(code, product, name, panels, PanelWidthMm, PanelHeightMm, spec, 2, pre);
        }

        private void AddLots()
        {
            // 작업 중인 Lot
            AddLot("P26110004102", "DS-4L-0815", "IoT 모듈 4L", 4, "C15", true);
            AddLot("P26110004110", "DS-6L-1042", "스마트폰 메인보드 6L", 5, "C20", true);
            AddLot("P26110004115", "DS-8L-2210", "서버 백플레인 8L", 3, "C25", true);
            AddLot("P26110004119", "DS-6L-1042", "스마트폰 메인보드 6L", 7, "C20", true);
            AddLot("P26110004099", "DS-4L-0815", "IoT 모듈 4L", 6, "C15", true);
            AddLot("P26110004087", "DS-12L-3301", "통신 장비 12L", 3, "C35", true);
            AddLot("P26110004071", "DS-6L-1042", "스마트폰 메인보드 6L", 6, "C20", true);
            AddLot("P26110004075", "DS-4L-0815", "IoT 모듈 4L", 5, "C15", true);
            // 투입 대기 Lot (스캔 시연용)
            AddLot("P26110004131", "DS-6L-1042", "스마트폰 메인보드 6L", 6, "C20", true);
            AddLot("P26110004133", "DS-6L-1042", "스마트폰 메인보드 6L", 2, "C20", true);
            AddLot("P26110004136", "DS-8L-2210", "서버 백플레인 8L", 3, "C25", true);
            AddLot("P26110004140", "DS-4L-0815", "IoT 모듈 4L", 4, "C20", false);
            AddLot("P26110004142", "DS-12L-3301", "통신 장비 12L", 3, "C35", true);
            AddLot("P26110004150", "DS-4L-0815", "IoT 모듈 4L", 8, "C15", true);
            AddLot("P26110004152", "DS-6L-1042", "스마트폰 메인보드 6L", 10, "C20", true);
        }

        private TankInfo Plating(int no, string rack, string lotCode, double pv, double volt, double temp, int elapsedSec, int devSec)
        {
            var lot = _lots[lotCode];
            var lots = new List<LotInfo> { lot };
            int sv = PlatingRules.CurrentSv(lot.CopperSpec, PlatingRules.AreaDm2(lots));
            return new TankInfo(no, TankState.Plating, rack, lots, sv, pv, volt, temp, SampleNow.AddSeconds(-elapsedSec), null, devSec);
        }

        private TankInfo Done(int no, string rack, string lotCode, double pv, double volt, double temp, int doneAgoSec)
        {
            var lot = _lots[lotCode];
            var lots = new List<LotInfo> { lot };
            int sv = PlatingRules.CurrentSv(lot.CopperSpec, PlatingRules.AreaDm2(lots));
            var done = SampleNow.AddSeconds(-doneAgoSec);
            int minutes = PlatingRules.ConditionFor(lot.CopperSpec).Minutes;
            return new TankInfo(no, TankState.Done, rack, lots, sv, pv, volt, temp, done.AddMinutes(-minutes), done, 0);
        }

        private static TankInfo Idle(int no, double temp)
        {
            return new TankInfo(no, TankState.Idle, "", null, 0, double.NaN, double.NaN, temp, null, null, 0);
        }

        private void AddTanks()
        {
            _tanks.Add(Plating(1, "RK-014", "P26110004102", 496, 3.42, 25.3, 20 * 60 + 48, 0));
            _tanks.Add(Plating(2, "RK-021", "P26110004110", 590.9, 3.55, 28.0, 30 * 60, 0));   // 편차 정확히 5.0 %, 온도 상한 28.0 = 정상
            _tanks.Add(Idle(3, 25.1));
            _tanks.Add(Plating(4, "RK-009", "P26110004115", 409, 3.71, 28.4, 41 * 60 + 10, 0));   // 온도 경고
            _tanks.Add(Plating(5, "RK-033", "P26110004119", 818, 3.62, 25.8, 27 * 60 + 40, 47));   // 전류 이탈
            _tanks.Add(Done(6, "RK-018", "P26110004099", 744, 3.38, 25.0, 4 * 60 + 20));
            _tanks.Add(Done(7, "RK-027", "P26110004087", 467, 4.02, 24.4, 12 * 60 + 5));          // 과도금
            _tanks.Add(Idle(8, 31.2));                                                              // 신규 투입 불가
        }

        private void AddAlarm(string hhmmss, int tank, StatusKind kind, string text)
        {
            var t = TimeSpan.Parse(hhmmss);
            _alarms.Add(new AlarmEntry(SampleNow.Date + t, tank, kind, text));
        }

        private void AddAlarms()
        {
            AddAlarm("14:51:43", 5, StatusKind.Alarm, "전류 편차 -6.1 % (한계 ±5.0 %)");
            AddAlarm("14:50:26", 7, StatusKind.Warn, "과도금 경고 · 완료 후 10분 경과");
            AddAlarm("14:44:52", 4, StatusKind.Warn, "온도 경고 28.4 ℃ (상한 28.0)");
            AddAlarm("14:41:09", 3, StatusKind.Warn, "SAP 전송 실패 · P26110004075");
            AddAlarm("14:40:25", 7, StatusKind.Info, "도금 완료 · 랙 RK-027 인출 대기");
            AddAlarm("14:26:47", 8, StatusKind.Warn, "온도 경고 31.2 ℃ · 신규 투입 불가");
            AddAlarm("14:22:30", 2, StatusKind.Info, "투입 RK-021 · 전류 SV 622 A · 45분");
            AddAlarm("14:09:57", 2, StatusKind.Warn, "SAP 전송 실패 · P26110004071");
            AddAlarm("14:06:12", 6, StatusKind.Alarm, "전류 편차 +5.4 % (한계 ±5.0 %)");
            AddAlarm("14:05:40", 6, StatusKind.Run, "전류 정상 복귀 · 편차 +2.1 %");
        }

        private void AddRecords()
        {
            string[][] pool =
            {
                new[] { "DS-6L-1042", "C20", "6" }, new[] { "DS-4L-0815", "C15", "4" }, new[] { "DS-8L-2210", "C25", "3" },
                new[] { "DS-12L-3301", "C35", "3" }, new[] { "DS-4L-0815", "C20", "5" }, new[] { "DS-6L-1042", "C15", "7" },
            };
            string[] workers = { "김민수", "박지훈", "이서연", "최영호" };
            var end = SampleNow.AddMinutes(-9);
            for (int i = 0; i < 21; i++)
            {
                var p = pool[(i * 5 + i / 3) % pool.Length];
                int panels = int.Parse(p[2]);
                string spec = p[1];
                int tank = spec == "C35" ? 7 + i % 2 : 1 + (i * 3 + 1) % 8;
                var lot = new LotInfo("P" + end.ToString("yyMM") + (4000 + 120 - i * 3).ToString("0000000"), p[0], "", panels,
                    PanelWidthMm, PanelHeightMm, spec, 2, true);
                double area = PlatingRules.AreaDm2(lot);
                int sv = PlatingRules.CurrentSv(spec, area);
                var cond = PlatingRules.ConditionFor(spec);
                bool alarm = i % 7 == 3;
                double pvAvg = sv * (alarm ? 0.972 : 1.0 - ((i * 7) % 9 - 4) / 1000.0);
                _records.Add(new PlatingRecord(tank, "RK-" + (3 + (i * 11) % 37).ToString("000"), lot.Code, lot.ProductCode, panels, spec,
                    area, sv, pvAvg, end.AddMinutes(-cond.Minutes).AddSeconds(-(i * 13) % 50), end.AddSeconds(-(i * 13) % 50), alarm,
                    workers[(i * 3) % workers.Length]));
                end = end.AddMinutes(-(37 + (i * 17) % 53));
            }
        }
    }
}
