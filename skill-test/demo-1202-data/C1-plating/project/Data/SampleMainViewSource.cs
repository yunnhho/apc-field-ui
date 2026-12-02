using System;
using System.Collections.Generic;
using System.Linq;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    internal enum SampleScenario { Normal, Empty, Overflow, Offline }

    /// <summary>화면 확인·render용 샘플 데이터. 장면(정상 운전·근무 시작 직후·넘침·통신 끊김)마다 서로 맞는 값을 준다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 2, 11, 48, 20);
        private const string LongName = "고다층 서버용 메인보드 12층 임피던스 제어 · 블라인드 비아 · 무전해 니켈 금도금 포함 사양 Rev.C 양산 승인품";

        private readonly SampleScenario _scenario;
        private readonly List<TankInfo> _tanks;
        private readonly List<AlarmRecord> _alarms;
        private readonly List<UnsentRecord> _unsent;
        private readonly Dictionary<string, LotInfo> _sapLots = new Dictionary<string, LotInfo>();
        private readonly int _unsentTotalOverride;
        private readonly CommState _comm;

        public SampleMainViewSource() : this(SampleScenario.Normal) { }

        public SampleMainViewSource(SampleScenario scenario)
        {
            _scenario = scenario;
            bool longNames = scenario == SampleScenario.Overflow;
            var a = Lot("P26110004127", "PCB-4L-H2104", longNames ? LongName : "스마트폰 메인보드 4층", 8, 510, 610, "C20");
            var b = Lot("P26110004131", "PCB-6L-K0911", "웨어러블 센서 모듈 6층", 6, 510, 610, "C15");
            var c = Lot("P26110004098", "PCB-2L-T3307", "LED 조명 드라이버 2층", 6, 500, 500, "C15");
            var d1 = Lot("P26110004142", "PCB-6L-M1180", longNames ? LongName : "차량용 BMS 제어보드 6층", 3, 510, 610, "C25");
            var d2 = Lot("P26110004150", "PCB-6L-M1180", longNames ? LongName : "차량용 BMS 제어보드 6층", 2, 510, 610, "C25");
            var e = Lot("P26110004160", "PCB-4L-R5521", "산업용 PLC 입출력 보드 4층", 4, 510, 610, "C20");
            var f = Lot("P26110004101", "PCB-8L-S7702", "서버 전원 모듈 8층", 7, 510, 610, "C25");
            var g = Lot("P26110004170", "PCB-8L-S9015", longNames ? LongName : "전력 변환 보드 8층 두꺼운 동박", 3, 510, 610, "C35");
            foreach (var l in new[] { a, b, c, d1, d2, e, f, g }) _sapLots[l.LotNo] = l;
            // 스캔해 볼 수 있는 대기 Lot (정상 · 사양 다름 · 전공정 미완료 · 24장 초과)
            AddSap(Lot("P26110004201", "PCB-4L-H2104", "스마트폰 메인보드 4층", 5, 510, 610, "C20"));
            AddSap(Lot("P26110004202", "PCB-6L-K0911", "웨어러블 센서 모듈 6층", 4, 510, 610, "C25"));
            AddSap(Lot("P26110004203", "PCB-4L-R5521", "산업용 PLC 입출력 보드 4층", 4, 510, 610, "C20", false));
            AddSap(Lot("P26110004204", "PCB-2L-T3307", "LED 조명 드라이버 2층", 22, 250, 300, "C20"));
            AddSap(Lot("P26110004205", "PCB-4L-H2104", "스마트폰 메인보드 4층", 4, 510, 610, "C20"));

            _tanks = new List<TankInfo>();
            _alarms = new List<AlarmRecord>();
            _unsent = new List<UnsentRecord>();
            _unsentTotalOverride = -1;

            if (scenario == SampleScenario.Empty)
            {
                for (int i = 1; i <= 8; i++) _tanks.Add(new TankInfo(i, true, TankPhase.Idle, "", null, null, null, null, null, null, null, 0));
                _comm = new CommState(true, true, "11:48:10");
                return;
            }

            _tanks.Add(Running(1, "RK-014", new[] { a }, 991, 6.12m, 28.0m, 1265, 0));
            _tanks.Add(Running(2, "RK-009", new[] { b }, 752, 5.34m, 24.3m, 348, 0));
            _tanks.Add(Running(3, "RK-022", new[] { c }, 570, 4.77m, 22.0m, 1830, 41));   // PV 570 = SV 600의 5.0 %: 경계라 정상
            _tanks.Add(new TankInfo(4, true, TankPhase.Idle, "", null, null, null, null, 25.4m, null, null, 0));
            _tanks.Add(Running(5, "RK-031", new[] { d1, d2 }, 638, 5.08m, 24.9m, 2210, 48));
            _tanks.Add(new TankInfo(6, true, TankPhase.Done, "RK-004", new[] { e }, null, null, null, 25.0m, null, new DateTime(2026, 12, 2, 11, 44, 10), 0));
            _tanks.Add(new TankInfo(7, true, TankPhase.Done, "RK-017", new[] { f }, null, null, null, 24.1m, null, new DateTime(2026, 12, 2, 11, 36, 0), 0));
            _tanks.Add(Running(8, "RK-026", new[] { g }, 470, 6.90m, 29.4m, 2490, 0));

            AddAlarm(11, 48, 2, StatusKind.Alarm, 5, "전류 이탈 · " + PlatingRules.DeviationText(684, 638));
            AddAlarm(11, 46, 0, StatusKind.Warn, 7, "과도금 경고 · 랙 RK-017 완료 후 10분 경과");
            AddAlarm(11, 44, 12, StatusKind.Warn, 8, PlatingRules.TempText(29.4m));
            AddAlarm(11, 44, 10, StatusKind.Info, 6, "도금 완료 · 랙 RK-004");
            AddAlarm(11, 36, 0, StatusKind.Info, 7, "도금 완료 · 랙 RK-017");
            AddAlarm(11, 33, 20, StatusKind.Run, 3, "온도 22.0 ℃ 허용 범위 복귀");
            AddAlarm(11, 31, 48, StatusKind.Warn, 3, PlatingRules.TempText(21.6m));
            AddAlarm(11, 25, 31, StatusKind.Run, 2, "전류 PV 747 A 허용 범위 복귀");
            AddAlarm(11, 23, 5, StatusKind.Alarm, 2, "전류 이탈 · " + PlatingRules.DeviationText(747, 701));
            AddAlarm(11, 9, 18, StatusKind.Warn, 3, "SAP 전송 실패 · P26110003975");
            AddAlarm(10, 58, 30, StatusKind.Info, 1, "도금 시작 · 랙 RK-014");

            _unsent.Add(new UnsentRecord("P26110003982", 2, new DateTime(2026, 12, 2, 11, 12, 44), "응답 시간 초과"));
            _unsent.Add(new UnsentRecord("P26110003975", 3, new DateTime(2026, 12, 2, 11, 9, 18), "SAP 거부 · 판넬 수 불일치"));
            string[] reasons = { "응답 시간 초과", "SAP 오류 · 일시 점검 중", "SAP 거부 · 전공정 미완료", "응답 시간 초과", "SAP 오류 · 일시 점검 중" };
            for (int i = 0; i < 9; i++)
                _unsent.Add(new UnsentRecord("P2611" + (3911 + i * 7 + i % 3).ToString("0000000"), 1 + (i * 5 + 2) % 8,
                    Day(11, 5, 0).AddSeconds(-(i * 143 + i * i % 37)), reasons[i % reasons.Length]));
            _comm = new CommState(true, true, "11:48:15");

            if (scenario == SampleScenario.Overflow) { _unsentTotalOverride = 999999; AddOverflowRows(); }
            if (scenario == SampleScenario.Offline) { MakeOffline(); _comm = new CommState(false, false, "11:41:07"); }
        }

        // 필드 초기화 순서 때문에 _comm은 생성자 끝에서 한 번만 정한다(Offline은 위에서 덮어씀).
        private void MakeOffline()
        {
            for (int i = 0; i < _tanks.Count; i++)
            {
                var t = _tanks[i];
                _tanks[i] = new TankInfo(t.No, false, t.Phase, t.Rack, t.Lots, null, null, null, null, null, t.FinishedAt, 0);
            }
            _alarms.RemoveAll(a => a.At < Day(11, 20, 0));   // 표 높이(11행)에 맞춘다
            _unsent.RemoveAt(_unsent.Count - 1);
            _alarms.Insert(0, new AlarmRecord(Day(11, 47, 55), StatusKind.Warn, 0, "SAP 응답 없음 · 전송 보류"));
            _alarms.Insert(0, new AlarmRecord(Day(11, 47, 50), StatusKind.Alarm, 0, "PLC 통신 끊김 · 1~8조 값 수신 중단"));
            _unsent.Insert(0, new UnsentRecord("P26110004160", 6, new DateTime(2026, 12, 2, 11, 44, 10), "SAP 응답 없음"));
        }

        private void AddOverflowRows()
        {
            for (int i = 0; i < 34; i++)
            {
                var kind = i % 5 == 0 ? StatusKind.Alarm : i % 3 == 0 ? StatusKind.Warn : i % 4 == 1 ? StatusKind.Run : StatusKind.Info;
                int tank = 1 + (i * 3) % 8;
                _alarms.Add(new AlarmRecord(Day(10, 55, 0).AddSeconds(-(i * 97 + i * i % 41) - 60), kind, tank,
                    kind == StatusKind.Alarm ? "전류 이탈 · " + PlatingRules.DeviationText(600 + i * 11, 540 + i * 9)
                    : kind == StatusKind.Warn ? PlatingRules.TempText(21.0m + i % 9)
                    : kind == StatusKind.Run ? "온도 " + PlatingRules.Fmt(24.0m + i % 4, "0.0") + " ℃ 허용 범위 복귀" : "도금 시작 · 랙 RK-" + (100 + i).ToString("000")));
            }
            for (int i = 0; i < 38; i++)
                _unsent.Add(new UnsentRecord("P2611" + (3900 + i * 7).ToString("0000000"), 1 + i % 8,
                    Day(11, 9, 0).AddSeconds(-(i * 131 + i * i % 53)), i % 4 == 0 ? "SAP 거부 · 판넬 수 불일치" : i % 3 == 0 ? "SAP 오류 · 일시 점검 중" : "응답 시간 초과"));
        }

        private static DateTime Day(int h, int m, int s) { return new DateTime(2026, 12, 2, h, m, s); }
        private void AddAlarm(int h, int m, int s, StatusKind kind, int tank, string text) { _alarms.Add(new AlarmRecord(Day(h, m, s), kind, tank, text)); }
        private void AddSap(LotInfo l) { _sapLots[l.LotNo] = l; }

        private static LotInfo Lot(string no, string code, string name, int panels, int w, int h, string spec, bool prevDone = true)
        {
            return new LotInfo(no, code, name, panels, w, h, spec, 2, prevDone);
        }

        private static TankInfo Running(int no, string rack, LotInfo[] lots, int pv, decimal volt, decimal temp, int remainSec, int outSec)
        {
            var plan = PlatingRules.Plan(lots);
            return new TankInfo(no, true, TankPhase.Plating, rack, lots, plan.SvA, pv, volt, temp, remainSec, null, outSec);
        }

        // ---- IMainViewSource ----
        public DateTime Now { get { return SampleNow; } }
        public CommState GetComm() { return _comm; }
        public IList<TankInfo> GetTanks() { return _tanks.ToList(); }
        public IList<AlarmRecord> GetAlarms() { return _alarms.OrderByDescending(a => a.At).ToList(); }

        public UnsentSummary GetUnsent()
        {
            var records = _unsent.OrderByDescending(u => u.CompletedAt).ToArray();
            return new UnsentSummary(_unsentTotalOverride >= 0 ? _unsentTotalOverride : records.Length, records);
        }

        public LotInfo FindLot(string lotNo)
        {
            LotInfo lot;
            return _sapLots.TryGetValue(lotNo, out lot) ? lot : null;
        }

        public int FindRunningTank(string lotNo)
        {
            foreach (var t in _tanks)
                if (t.Phase != TankPhase.Idle && t.Lots.Any(l => l.LotNo == lotNo)) return t.No;
            return 0;
        }

        public bool IsForeman(string badge) { return badge == "EMP-10021" || badge == "EMP-10034"; }

        public void StartPlating(int tankNo, string rack, IList<LotInfo> lots)
        {
            var plan = PlatingRules.Plan(lots);
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = new TankInfo(tankNo, true, TankPhase.Plating, rack, lots.ToArray(), plan.SvA, plan.SvA,
                5.00m, old.TempC, plan.Spec.Minutes * 60, null, 0);
            _alarms.Add(new AlarmRecord(SampleNow, StatusKind.Info, tankNo, "도금 시작 · 랙 " + rack));
        }

        public void ForceEnd(int tankNo, string foremanBadge, string reason, string detail)
        {
            var old = _tanks[tankNo - 1];
            _tanks[tankNo - 1] = new TankInfo(tankNo, true, TankPhase.Idle, "", null, null, null, null, old.TempC, null, null, 0);
            _alarms.Add(new AlarmRecord(SampleNow, StatusKind.Info, tankNo,
                "강제 종료 · " + reason + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + " · " + foremanBadge));
        }

        public bool Resend(string lotNo)
        {
            if (!_comm.SapOnline) return false;
            _unsent.RemoveAll(u => u.LotNo == lotNo);
            return true;
        }

        public IList<HistoryRow> SearchHistory(HistoryQuery q)
        {
            var rows = new List<HistoryRow>();
            if (_scenario == SampleScenario.Empty) return rows;
            string[] specs = { "C20", "C15", "C25", "C20", "C35", "C15", "C25", "C20" };
            string[] workers = { "김도현", "이서준", "박지민", "최하늘", "정우진" };
            var baseTime = new DateTime(2026, 12, 2, 11, 20, 0);
            for (int i = 0; i < 33; i++)
            {
                var spec = PlatingRules.FindSpec(specs[i % specs.Length]);
                int tank = spec.FirstTank == 7 ? 7 + i % 2 : 1 + (i * 3) % 8;
                int w = i % 7 == 3 ? 500 : 510, h = i % 7 == 3 ? 500 : 610;
                int panels = 3 + (i * 5) % 6;
                while (spec.DensityAsd * w * h * 2 * panels / 10000m > PlatingRules.RectifierRatedA) panels--;
                decimal area = (decimal)w * h * 2 * panels / 10000m;
                int sv = (int)Math.Round(spec.DensityAsd * area, MidpointRounding.AwayFromZero);
                bool alarm = i % 6 == 2;
                var start = baseTime.AddMinutes(-(i * 53 + i * 7 % 29));
                int pv = (int)Math.Round(sv * (alarm ? 0.96m : 0.985m + (i % 3) / 200m), MidpointRounding.AwayFromZero);
                rows.Add(new HistoryRow(tank, "RK-" + (1 + i * 7 % 36).ToString("000"), "P2611" + (4000 + i * 13).ToString("0000000"),
                    "PCB-" + (i % 3 == 0 ? "4L-H2104" : i % 3 == 1 ? "6L-K0911" : "8L-S7702"), panels, spec.Name, area, sv, pv,
                    start, start.AddMinutes(spec.Minutes).AddSeconds(i * 11 % 50), spec.Minutes, alarm, workers[i % workers.Length]));
            }
            return rows.Where(r => r.StartedAt.Date >= q.From.Date && r.StartedAt.Date <= q.To.Date
                && (q.TankNo == 0 || r.TankNo == q.TankNo)
                && r.LotNo.IndexOf(q.LotNo, StringComparison.OrdinalIgnoreCase) >= 0
                && r.ProductCode.IndexOf(q.ProductCode, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }
    }
}
