using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 시각은 만든 시점(Now) 기준 상대값.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string Foreman = "EMP-10027";
        private static readonly string[] Operators = { "김민수", "이정훈", "박서연", "최영호", "정다은" };
        private static readonly string[] SpecCycle = { "C20", "C15", "C25", "C20", "C35", "C15", "C25" };
        private static readonly string[][] Products =
        {
            new[] { "AH-2204-K1", "차량 ECU 기판" }, new[] { "BM-1180-C2", "스마트폰 HDI 메인보드" },
            new[] { "CP-3302-A5", "서버 백플레인" }, new[] { "DR-0915-B3", "전원 모듈 기판" },
            new[] { "EF-7710-D1", "산업용 제어 보드" },
        };

        private readonly List<LotInfo> _lots = new List<LotInfo>();
        private readonly TankState[] _tanks = new TankState[PlatingRules.TankCount];
        private readonly List<AlarmRecord> _alarms = new List<AlarmRecord>();
        private readonly List<UnsentRecord> _unsent = new List<UnsentRecord>();
        private readonly DateTime _created = DateTime.Now;

        public SampleMainViewSource()
        {
            BuildLots();
            BuildTanks();
            BuildAlarms();
            _unsent.Add(new UnsentRecord("P26110003988", 2, _created.AddMinutes(-37)));
            _unsent.Add(new UnsentRecord("P26110003991", 2, _created.AddMinutes(-37)));
            _unsent.Add(new UnsentRecord("P26110003975", 6, _created.AddMinutes(-52)));
        }

        public DateTime Now { get { return DateTime.Now; } }

        public IList<TankState> GetTanks() { return (TankState[])_tanks.Clone(); }

        public LotInfo FindLot(string lotNo) { return _lots.Find(l => l.LotNo == lotNo); }

        public IList<AlarmRecord> GetAlarms() { return _alarms.ToArray(); }

        public IList<UnsentRecord> GetUnsent() { return _unsent.ToArray(); }

        public bool IsForeman(string badge) { return badge == Foreman; }

        public void StartPlating(int tankNo, string rack, LotInfo[] lots)
        {
            double asd; int minutes;
            PlatingRules.TryCondition(lots[0].Spec, out asd, out minutes);
            int sv = PlatingRules.CurrentSv(asd, PlatingRules.AreaDm2(lots));
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = new TankState(tankNo, rack, lots, Now, minutes, sv, sv, 3.40, old.TempC, 0);
        }

        public void ConfirmRackOut(int tankNo)
        {
            _tanks[tankNo - 1] = TankState.Idle(tankNo, _tanks[tankNo - 1].TempC);
        }

        public void ForceStop(int tankNo, string badge, string reason, string note)
        {
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = TankState.Idle(tankNo, old.TempC);
            string text = old.Rack + " 조기 인출 · " + reason + (string.IsNullOrEmpty(note) ? "" : " (" + note + ")");
            _alarms.Insert(0, new AlarmRecord(Now, tankNo, StatusKind.Info, "기록", "강제 종료 " + text));
        }

        // ── Lot (SAP) ────────────────────────────────────────────────
        private void BuildLots()
        {
            // 판넬 크기: A 510×610, B 410×510, C 340×510
            AddLot("P26110004101", 0, 6, 410, 510, "C15", true);
            AddLot("P26110004102", 1, 5, 410, 510, "C15", true);
            AddLot("P26110004110", 2, 5, 510, 610, "C20", true);
            AddLot("P26110004111", 3, 4, 340, 510, "C20", true);
            AddLot("P26110004112", 0, 4, 510, 610, "C25", true);
            AddLot("P26110004113", 4, 2, 340, 510, "C25", true);
            AddLot("P26110004114", 1, 3, 510, 610, "C15", true);
            AddLot("P26110004115", 2, 5, 340, 510, "C15", true);
            AddLot("P26110004116", 3, 7, 410, 510, "C25", true);
            AddLot("P26110004117", 0, 1, 340, 510, "C25", true);
            AddLot("P26110004118", 4, 3, 510, 610, "C35", true);
            AddLot("P26110004119", 1, 3, 410, 510, "C35", true);
            AddLot("P26110004125", 2, 6, 340, 510, "C35", true);
            AddLot("P26110004120", 3, 6, 510, 610, "C20", true);
            AddLot("P26110004121", 0, 5, 410, 510, "C20", true);
            AddLot("P26110004130", 1, 4, 510, 610, "C25", true);
            AddLot("P26110004140", 2, 5, 510, 610, "C35", true);
            AddLot("P26110004150", 4, 4, 510, 610, "C20", false);
            AddLot("P26110004160", 3, 12, 410, 510, "C15", true);
            AddLot("P26110004170", 0, 20, 510, 610, "C20", true);
        }

        private void AddLot(string no, int product, int panels, int w, int h, string spec, bool prevDone)
        {
            _lots.Add(new LotInfo(no, Products[product][0], Products[product][1], panels, w, h, spec, 2, prevDone));
        }

        // ── 도금조 ───────────────────────────────────────────────────
        private TankState Plating(int no, string rack, int startAgoMin, int pv, double volt, double temp, int outSec, params string[] lotNos)
        {
            var lots = new LotInfo[lotNos.Length];
            for (int i = 0; i < lots.Length; i++) lots[i] = FindLot(lotNos[i]);
            double asd; int minutes;
            PlatingRules.TryCondition(lots[0].Spec, out asd, out minutes);
            int sv = PlatingRules.CurrentSv(asd, PlatingRules.AreaDm2(lots));
            return new TankState(no, rack, lots, _created.AddMinutes(-startAgoMin).AddSeconds(-17), minutes, sv, pv, volt, temp, outSec);
        }

        private void BuildTanks()
        {
            // 1조 C15 SV 820 정상 / 2조 C20 SV 900, PV 945 = +5.0 % 경계(정상), 온도 28.0 경계(정상)
            // 3조 C25 SV 700, PV 652 = −6.9 %가 42초 → 알람 / 4조 C15 완료 3분 경과(인출 대기)
            // 5조 C25 온도 29.1 → 경고 / 6조 비어 있음 / 7조 C35 PV +7.1 %가 12초(30초 미만 → 정상), 온도 22.0 경계
            // 8조 C35 완료 12분 경과 → 과도금 경고
            _tanks[0] = Plating(1, "RK-021", 20, 918, 3.38, 25.3, 0, "P26110004101", "P26110004102");
            _tanks[1] = Plating(2, "RK-034", 28, 945, 3.52, 28.0, 0, "P26110004110", "P26110004111");
            _tanks[2] = Plating(3, "RK-017", 18, 652, 3.11, 26.1, 42, "P26110004112", "P26110004113");
            _tanks[3] = Plating(4, "RK-045", 34 + 3, 722, 3.27, 24.8, 0, "P26110004114", "P26110004115");
            _tanks[4] = Plating(5, "RK-052", 26, 718, 3.44, 29.1, 0, "P26110004116", "P26110004117");
            _tanks[5] = TankState.Idle(6, 24.6);
            _tanks[6] = Plating(7, "RK-008", 40, 835, 3.95, 22.0, 12, "P26110004118", "P26110004119");
            _tanks[7] = Plating(8, "RK-063", 63 + 12, 520, 3.20, 25.9, 0, "P26110004125");
        }

        // ── 알람 이력(최신이 위, 고장 → 복귀 순서) ─────────────────────
        private void BuildAlarms()
        {
            A(0, 3, StatusKind.Alarm, "알람", "전류 이탈 652 A (SV 700 A)", 0);
            A(2, 8, StatusKind.Warn, "경고", "과도금 경고 · 완료 12분 경과", 0);
            A(5, 5, StatusKind.Warn, "경고", "온도 상한 초과 29.1 ℃ (상한 28.0)", 0);
            A(19, 1, StatusKind.Run, "복귀", "온도 정상 복귀 22.4 ℃", 0);
            A(33, 1, StatusKind.Warn, "경고", "온도 하한 미달 21.7 ℃ (하한 22.0)", 0);
            A(47, 6, StatusKind.Info, "기록", "RK-040 인출 · 강제 종료 (설비 이상)", 0);
            A(58, 2, StatusKind.Run, "복귀", "전류 정상 복귀 861 A (SV 900 A)", 0);
            A(63, 2, StatusKind.Alarm, "알람", "전류 이탈 826 A (SV 900 A)", 0);
            A(79, 4, StatusKind.Warn, "경고", "온도 상한 초과 28.6 ℃ (상한 28.0)", 0);
            A(94, 4, StatusKind.Run, "복귀", "온도 정상 복귀 27.8 ℃", 0);
            A(112, 6, StatusKind.Run, "복귀", "온도 정상 복귀 23.1 ℃", 0);
            A(121, 6, StatusKind.Warn, "경고", "온도 하한 미달 21.4 ℃ (하한 22.0)", 0);
        }

        private void A(int minutesAgo, int tank, StatusKind kind, string word, string text, int sec)
        {
            _alarms.Add(new AlarmRecord(_created.AddMinutes(-minutesAgo).AddSeconds(-(minutesAgo * 7 % 41)), tank, kind, word, text));
        }

        // ── 실적 조회 ────────────────────────────────────────────────
        public IList<ResultRow> SearchResults(ResultQuery q)
        {
            var rows = new List<ResultRow>();
            DateTime today = _created.Date;
            for (int d = 0; d <= 14; d++)
            {
                DateTime day = today.AddDays(-d);
                if (day < q.From.Date || day > q.To.Date) continue;
                for (int k = 0; k < 11; k++) AddResultRows(rows, day, d, k, q);
            }
            rows.Sort((a, b) => b.Start.CompareTo(a.Start));
            return rows;
        }

        private void AddResultRows(List<ResultRow> rows, DateTime day, int d, int k, ResultQuery q)
        {
            string spec = SpecCycle[(d * 3 + k) % SpecCycle.Length];
            int tank = (d * 3 + k * 5) % 8 + 1;
            if (spec == "C35") tank = 7 + (d + k) % 2;
            double asd; int minutes;
            PlatingRules.TryCondition(spec, out asd, out minutes);
            DateTime start = day.AddHours(6).AddMinutes(k * 71 + d * 13 % 29).AddSeconds((d * 17 + k * 23) % 60);
            DateTime end = start.AddMinutes(minutes).AddSeconds((k * 11) % 40);
            if (end > _created) return;
            int lotCount = 1 + (d + k) % 3 % 2 + (k % 5 == 0 ? 1 : 0);
            bool alarm = (d * 5 + k * 3) % 7 == 0;
            int pvShift = (d * 7 + k * 5) % 19 - 9;
            var prod = Products[(d + k * 2) % Products.Length];
            for (int i = 0; i < lotCount; i++)
            {
                int panels = 3 + (d + k * 3 + i * 2) % 5;
                double area = panels * (i % 2 == 0 ? 41.82 : 34.68);
                int sv = PlatingRules.CurrentSv(asd, area);
                string lotNo = "P2611" + (3900 + d * 11 + k * 3 + i).ToString("0000000");
                string rack = "RK-" + ((d * 7 + k * 3) % 60 + 1).ToString("000");
                if (q.TankNo != 0 && q.TankNo != tank) continue;
                if (q.LotNo.Length > 0 && !lotNo.Contains(q.LotNo)) continue;
                if (q.ProductCode.Length > 0 && prod[0].IndexOf(q.ProductCode, StringComparison.OrdinalIgnoreCase) < 0) continue;
                rows.Add(new ResultRow(tank, rack, lotNo, prod[0], panels, spec, area, sv, sv + pvShift + (alarm ? -14 : 0),
                    start, end, minutes, alarm, Operators[(d + k) % Operators.Length]));
            }
        }
    }
}
