using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace PlatingLotTracker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 값은 서로 맞는다(SV는 규칙 함수로 계산, 알람 이력·미전송 건은 도금조 상태와 일치).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 1, 14, 52, 30);

        // Lot: 코드, 제품 코드, 제품명, 판넬 수, 가로, 세로, 동두께 사양, 면 수, 전공정 완료
        private static LotInfo L(string tail, string product, string name, int panels, int w, int h, string spec, bool pre)
        {
            return new LotInfo("P2611" + tail, product, name, panels, w, h, spec, 2, pre);
        }

        private static readonly LotInfo[] Catalog =
        {
            L("0004101", "BM-2210", "차량용 ECU 6L", 10, 340, 410, "C15", true),
            L("0004087", "LD-3305", "LED 드라이버", 8, 340, 410, "C20", true),
            L("0004090", "LD-3305", "LED 드라이버", 6, 340, 410, "C20", true),
            L("0004066", "BT-1180", "배터리 BMS", 5, 500, 600, "C20", true),
            L("0004072", "SV-7740", "서버 백플레인", 4, 510, 610, "C25", true),
            L("0004075", "SV-7740", "서버 백플레인", 3, 510, 610, "C25", true),
            L("0004110", "CM-5021", "통신 모듈", 12, 250, 350, "C15", true),
            L("0004120", "HD-9902", "HDI 메인보드", 6, 340, 410, "C35", true),
            // 투입 대기 후보 (스캔 시험용)
            L("0004130", "BM-2210", "차량용 ECU 6L", 8, 340, 410, "C15", true),
            L("0004131", "BM-2210", "차량용 ECU 6L", 6, 340, 410, "C15", true),
            L("0004132", "LD-3305", "LED 드라이버", 4, 340, 410, "C20", true),
            L("0004133", "CM-5021", "통신 모듈", 24, 340, 410, "C15", true),
            L("0004134", "CM-5021", "통신 모듈", 5, 250, 350, "C15", false),
            L("0004135", "HD-9902", "HDI 메인보드", 5, 340, 410, "C35", true),
            L("0004136", "SV-7740", "서버 백플레인", 6, 340, 410, "C25", true),
        };

        private readonly List<TankInfo> _tanks = new List<TankInfo>();
        private readonly List<AlarmRecord> _alarms = new List<AlarmRecord>();
        private readonly List<UnsentRecord> _unsent = new List<UnsentRecord>();

        public SampleMainViewSource()
        {
            var now = SampleNow;
            _tanks.Add(Plating(1, "RK-004", new[] { "0004101" }, now.AddSeconds(-(34 * 60 - 100)), 0.99, 11.8, 24.6, 0));
            _tanks.Add(new TankInfo(2, TankMode.Idle, null, null, null, null, null, 25.3, null, null, 0));
            _tanks.Add(Plating(3, "RK-011", new[] { "0004087", "0004090" }, now.AddSeconds(-(45 * 60 - 1395)), 1.01, 12.4, 25.1, 0));
            _tanks.Add(PlatingPv(4, "RK-007", new[] { "0004066" }, now.AddSeconds(-(45 * 60 - 2320)), 630, 12.0, 28.0, 0));   // PV는 SV +5.0 %, 온도 상한 28.0 = 정상
            _tanks.Add(Plating(5, "RK-015", new[] { "0004072", "0004075" }, now.AddSeconds(-(51 * 60 - 1530)), 0.922, 13.1, 26.3, 42));
            _tanks.Add(new TankInfo(6, TankMode.Done, "RK-002", new[] { Find("0004110") }, null, null, null, 25.8,
                new DateTime(2026, 12, 1, 14, 7, 20), new DateTime(2026, 12, 1, 14, 41, 20), 0));
            _tanks.Add(Plating(7, "RK-019", new[] { "0004120" }, now.AddSeconds(-(63 * 60 - 2145)), 1.0, 14.2, 29.4, 0));
            _tanks.Add(new TankInfo(8, TankMode.Idle, null, null, null, null, null, 19.2, null, null, 0));

            var a5 = _tanks[4];
            Add(14, 51, 21, StatusKind.Warn, "SAP", "SAP 전송 실패 · 6조 P26110004110 완료 실적");
            Add(14, 51, 20, StatusKind.Warn, "6조", "과도금 경고 · 완료 14:41:20 후 10분 경과");
            Add(14, 49, 48, StatusKind.Alarm, "5조", "전류 이탈 " + PlatingRules.F0(a5.CurrentPv.Value) + " A (SV " + PlatingRules.F0(a5.CurrentSv.Value) + " A) 30초 지속");
            Add(14, 47, 5, StatusKind.Warn, "7조", "온도 상한 초과 29.4 ℃ (상한 28.0)");
            Add(14, 46, 10, StatusKind.Info, "4조", "투입 RK-007 · Lot 1건");
            Add(14, 44, 12, StatusKind.Warn, "8조", "온도 하한 미만 19.2 ℃ (하한 20.0) · 신규 투입 불가");
            Add(14, 41, 20, StatusKind.Run, "6조", "도금 완료 · 랙 인출 대기");
            Add(14, 30, 45, StatusKind.Info, "3조", "투입 RK-011 · Lot 2건");
            Add(14, 27, 0, StatusKind.Info, "5조", "투입 RK-015 · Lot 2건");
            Add(14, 25, 15, StatusKind.Info, "7조", "투입 RK-019 · Lot 1건");
            Add(14, 20, 10, StatusKind.Info, "1조", "투입 RK-004 · Lot 1건");
            Add(14, 20, 3, StatusKind.Warn, "SAP", "SAP 전송 실패 · 2조 P26110003987 완료 실적");
            Add(14, 19, 52, StatusKind.Run, "2조", "도금 완료 · 랙 인출");
            Add(14, 9, 35, StatusKind.Run, "4조", "전류 정상 복귀 598 A");
            Add(14, 8, 20, StatusKind.Alarm, "4조", "전류 이탈 561 A (SV 600 A) 30초 지속");
            Add(14, 7, 20, StatusKind.Info, "6조", "투입 RK-002 · Lot 1건");
            Add(13, 58, 41, StatusKind.Warn, "3조", "온도 하한 미만 21.6 ℃ (하한 22.0)");
            Add(13, 55, 8, StatusKind.Run, "3조", "온도 정상 복귀 22.4 ℃");
            Add(13, 41, 17, StatusKind.Info, "2조", "투입 RK-009 · Lot 1건");
            Add(13, 12, 50, StatusKind.Warn, "7조", "온도 상한 초과 28.6 ℃ (상한 28.0)");
            Add(12, 58, 3, StatusKind.Run, "5조", "도금 완료 · 랙 인출");

            _unsent.Add(new UnsentRecord(6, "P26110004110", new DateTime(2026, 12, 1, 14, 41, 20)));
            _unsent.Add(new UnsentRecord(2, "P26110003987", new DateTime(2026, 12, 1, 14, 19, 52)));
        }

        private void Add(int h, int m, int s, StatusKind kind, string unit, string text)
        {
            _alarms.Add(new AlarmRecord(new DateTime(2026, 12, 1, h, m, s), kind, unit, text));
        }

        private static LotInfo Find(string tail)
        {
            foreach (var l in Catalog) if (l.Code.EndsWith(tail)) return l;
            return null;
        }

        private static TankInfo Plating(int no, string rack, string[] tails, DateTime started, double pvFactor, double volt, double temp, int devSec)
        {
            var lots = new List<LotInfo>();
            foreach (var t in tails) lots.Add(Find(t));
            int sv = PlatingRules.CurrentSv(lots);
            return new TankInfo(no, TankMode.Plating, rack, lots, sv, (int)Math.Round(sv * pvFactor), volt, temp, started, null, devSec);
        }

        private static TankInfo PlatingPv(int no, string rack, string[] tails, DateTime started, int pv, double volt, double temp, int devSec)
        {
            var lots = new List<LotInfo>();
            foreach (var t in tails) lots.Add(Find(t));
            return new TankInfo(no, TankMode.Plating, rack, lots, PlatingRules.CurrentSv(lots), pv, volt, temp, started, null, devSec);
        }

        public DateTime Now { get { return SampleNow; } }

        public IList<TankInfo> GetTanks() { return _tanks.ToArray(); }

        public LotInfo FindLot(string lotCode)
        {
            foreach (var l in Catalog) if (l.Code == lotCode) return l;
            return null;
        }

        public int GetLotTank(string lotCode)
        {
            foreach (var t in _tanks)
                if (t.Mode != TankMode.Idle) foreach (var l in t.Lots) if (l.Code == lotCode) return t.No;
            return 0;
        }

        public IList<AlarmRecord> GetRecentAlarms() { return _alarms.ToArray(); }

        public IList<UnsentRecord> GetUnsent() { return _unsent.ToArray(); }

        public bool IsForeman(string badge) { return badge == "EMP-10234" || badge == "EMP-10871"; }

        public void StartPlating(int tankNo, string rack, IList<LotInfo> lots)
        {
            int sv = PlatingRules.CurrentSv(lots);
            Replace(new TankInfo(tankNo, TankMode.Plating, rack, lots, sv, sv, 12.5, 25.0, SampleNow, null, 0));
            _alarms.Insert(0, new AlarmRecord(SampleNow, StatusKind.Info, tankNo + "조", "투입 " + rack + " · Lot " + lots.Count + "건"));
        }

        public void ForceEnd(int tankNo, string foremanBadge, string reason, string detail)
        {
            var old = _tanks[tankNo - 1];
            Replace(new TankInfo(tankNo, TankMode.Idle, null, null, null, null, null, old.TempC, null, null, 0));
            string text = "강제 종료 · " + reason + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + " · " + foremanBadge;
            _alarms.Insert(0, new AlarmRecord(SampleNow, StatusKind.Warn, tankNo + "조", text));
        }

        private void Replace(TankInfo t) { _tanks[t.No - 1] = t; }

        // 제품: 코드, 가로, 세로, 사양
        private static readonly object[][] Products =
        {
            new object[] { "BM-2210", 340, 410, "C15" }, new object[] { "LD-3305", 340, 410, "C20" },
            new object[] { "BT-1180", 500, 600, "C20" }, new object[] { "SV-7740", 510, 610, "C25" },
            new object[] { "CM-5021", 250, 350, "C15" }, new object[] { "HD-9902", 340, 410, "C35" },
        };
        private static readonly string[] Operators = { "김민수", "박지훈", "이서연", "최도현", "정하늘" };

        public IList<ResultRow> QueryResults(ResultQuery q)
        {
            var rows = new List<ResultRow>();
            for (int i = 0; i < 33; i++)
            {
                var p = Products[i * 5 % Products.Length];
                string spec = (string)p[3];
                int w = (int)p[1], h = (int)p[2];
                double perPanel = (double)w * h * 2 / 10000.0;
                int max = (int)(PlatingRules.RectifierRatingA / (PlatingRules.DensityAsd(spec) * perPanel));
                int panels = Math.Min(4 + i * 7 % 17, max);
                double area = perPanel * panels;
                int sv = (int)Math.Round(PlatingRules.DensityAsd(spec) * area, MidpointRounding.AwayFromZero);
                int tank = spec == "C35" ? 7 + i % 2 : 1 + i * 3 % 8;
                var start = SampleNow.Date.AddDays(-(i / 6)).AddHours(6 + i * 37 % 16).AddMinutes(i * 13 % 60).AddSeconds(i * 29 % 60);
                int minutes = PlatingRules.Minutes(spec);
                bool alarm = i % 6 == 2;
                rows.Add(new ResultRow(tank, "RK-" + (1 + i * 5 % 20).ToString("000"), "P2611" + (3900 + i * 7).ToString("0000000"),
                    (string)p[0], panels, spec, area, sv, sv + (alarm ? -(sv / 14) : i % 5 - 2), start, start.AddMinutes(minutes), minutes,
                    alarm, Operators[i % Operators.Length]));
            }
            rows.Sort((a, b) => b.StartedAt.CompareTo(a.StartedAt));
            var result = new List<ResultRow>();
            foreach (var r in rows)
            {
                if (r.StartedAt.Date < q.From.Date || r.StartedAt.Date > q.To.Date) continue;
                if (q.TankNo != 0 && r.TankNo != q.TankNo) continue;
                if (q.LotNo.Length > 0 && r.LotNo.IndexOf(q.LotNo, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (q.ProductCode.Length > 0 && r.ProductCode.IndexOf(q.ProductCode, StringComparison.OrdinalIgnoreCase) < 0) continue;
                result.Add(r);
            }
            return result;
        }
    }
}
