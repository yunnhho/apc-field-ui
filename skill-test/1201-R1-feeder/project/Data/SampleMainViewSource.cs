using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SmtFeederVerify.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 서로 맞게: 세션의 OK 슬롯, 최근 스캔, 이력의 같은 작업 지시 행이 같은 기록에서 나온다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string ModelA = "MB-A720", ModelB = "MB-B310";
        private static readonly Regex ReelPattern = new Regex(@"^RL-(.+)-(\d{6})$");

        // 슬롯, 부품 코드, 품명 (MB-A720: 사용 16개, 슬롯 4·9·15·20 미사용)
        private static readonly string[][] ModelAParts =
        {
            new[] { "1", "RES-0402-103J", "칩 저항 0402 10kΩ 5%" },
            new[] { "2", "RES-0402-472J", "칩 저항 0402 4.7kΩ 5%" },
            new[] { "3", "RES-0603-102F", "칩 저항 0603 1kΩ 1%" },
            new[] { "4", "", "" },
            new[] { "5", "CAP-0603-225K", "MLCC 0603 2.2µF 10%" },
            new[] { "6", "CAP-0402-105K", "MLCC 0402 1µF 10%" },
            new[] { "7", "LED-0603-GRN", "LED 0603 녹색" },
            new[] { "8", "CAP-0402-104K", "MLCC 0402 100nF 10%" },
            new[] { "9", "", "" },
            new[] { "10", "IC-QFN32-7730", "MCU QFN32" },
            new[] { "11", "DIO-SOD123-B5819", "쇼트키 다이오드 SOD-123" },
            new[] { "12", "CAP-0805-106K", "MLCC 0805 10µF 10%" },
            new[] { "13", "RES-0402-000J", "칩 저항 0402 0Ω" },
            new[] { "14", "TR-SOT23-2N7002", "MOSFET SOT-23" },
            new[] { "15", "", "" },
            new[] { "16", "IC-SOP8-LM358", "OP-AMP SOP8" },
            new[] { "17", "CN-FPC-24P", "FPC 커넥터 24핀" },
            new[] { "18", "XTAL-3225-16M", "크리스털 16MHz" },
            new[] { "19", "IC-BGA64-5510", "PMIC BGA64" },
            new[] { "20", "", "" },
        };

        // MES 릴 조회 예외값. 그 밖의 릴은 DefaultReel이 준다.
        private static readonly Dictionary<string, ReelInfo> ReelOverrides = new Dictionary<string, ReelInfo>
        {
            { "RL-CAP-0402-105K-410022", new ReelInfo("CAP-0402-105K", 500, 0, 0, false) },      // 잔량 500개 = OK(경고 아님)
            { "RL-CAP-0805-106K-227315", new ReelInfo("CAP-0805-106K", 320, 0, 0, false) },      // 500개 미만 = 경고
            { "RL-IC-QFN32-7730-502318", new ReelInfo("IC-QFN32-7730", 1820, 3, 151.6, false) },
            { "RL-IC-QFN32-7730-502444", new ReelInfo("IC-QFN32-7730", 1500, 3, 171.4, false) }, // 168.0 h 초과
            { "RL-IC-SOP8-LM358-318877", new ReelInfo("IC-SOP8-LM358", 2400, 1, 40.2, false) },
            { "RL-IC-BGA64-5510-640105", new ReelInfo("IC-BGA64-5510", 900, 3, 168.0, false) },  // 168.0 h = 사용 가능
            { "RL-RES-0603-102F-390417", new ReelInfo("RES-0603-102F", 3000, 0, 0, true) },      // 품질 보류
        };

        private readonly Dictionary<string, FeederList> _lists = new Dictionary<string, FeederList>();
        private readonly List<ScanRecord> _history = new List<ScanRecord>();
        private readonly List<string> _unsent = new List<string>();
        private readonly DateTime _today = DateTime.Today;
        private readonly string _currentWorkOrder;
        private SetupSession _session;

        public SampleMainViewSource()
        {
            _lists[ModelA] = BuildList(ModelA, ModelAParts.Select(p => new FeederSlot(int.Parse(p[0]), p[1], p[2], p[1].Length > 0)).ToList());
            _lists[ModelB] = BuildList(ModelB, ModelAParts.Where(p => p[1].Length > 0).Take(12)
                .Select((p, i) => new FeederSlot(i + 1, p[1], p[2], true)).Concat(Enumerable.Range(13, 8).Select(n => new FeederSlot(n, "", "", false))).ToList());

            // 이전 날짜 이력(완료된 작업 지시)
            AddSetup(Wo(-2, 9), -2, new TimeSpan(7, 41, 10), ModelA, "EMP-31207", "EMP-90012");
            AddSetup(Wo(-2, 10), -2, new TimeSpan(13, 20, 5), ModelB, "EMP-31244", "EMP-90012");
            AddSetup(Wo(-1, 11), -1, new TimeSpan(7, 52, 33), ModelB, "EMP-31310", "EMP-90007");
            AddSetup(Wo(-1, 12), -1, new TimeSpan(14, 8, 47), ModelA, "EMP-31207", "EMP-90007");
            // 오늘: 013은 완료(MES 전송 실패 → 미전송), 014는 진행 중
            string done = Wo(0, 13);
            AddSetup(done, 0, new TimeSpan(7, 31, 20), ModelB, "EMP-31244", "EMP-90012");
            _unsent.Add(done);

            _currentWorkOrder = Wo(0, 14);
            _session = BuildCurrentSession();
        }

        private string Wo(int dayOffset, int no) { return "WO-" + _today.AddDays(dayOffset).ToString("yyMMdd") + "-" + no.ToString("000"); }

        private static FeederList BuildList(string model, IList<FeederSlot> slots) { return new FeederList(model, slots); }

        // ── IMainViewSource ───────────────────────────────────────────────
        public SetupSession LoadSession() { return _session; }

        public void SaveSession(SetupSession session) { _session = session; }

        public FeederList GetFeederList(string workOrder)
        {
            // 샘플: 작업 지시 번호 끝 3자리가 홀수면 MB-A720, 짝수면 MB-B310. 000은 MES 조회 실패.
            if (workOrder.EndsWith("-000")) return null;
            int no = int.Parse(workOrder.Substring(workOrder.Length - 3));
            return _lists[no % 2 == 0 ? ModelA : ModelB];
        }

        public ReelInfo GetReel(string reelBarcode)
        {
            ReelInfo info;
            if (ReelOverrides.TryGetValue(reelBarcode, out info)) return info;
            Match m = ReelPattern.Match(reelBarcode);
            if (!m.Success) return null;
            int number = int.Parse(m.Groups[2].Value);
            if (number == 0) return null;   // 샘플: 릴 번호 000000은 MES에 없음
            string part = m.Groups[1].Value;
            int msl = part.StartsWith("IC-") ? 3 : 0;
            return new ReelInfo(part, 1000 + number % 9 * 450, msl, msl > 0 ? number % 970 / 10.0 : 0, false);
        }

        public bool IsMounterRunning() { return false; }

        public void SetProductionPermit(bool on) { /* 샘플: PLC M200 쓰기 자리 */ }

        // 샘플: 이력에 나오는 반장 사번만 권한 있음(실제는 MES 권한 조회)
        public bool IsSupervisor(string badge) { return badge == "EMP-90012" || badge == "EMP-90007"; }

        public void AddScanRecord(ScanRecord record) { _history.Add(record); }

        public bool SaveSetupResult(SetupResult result) { return true; }

        public IList<string> GetUnsentWorkOrders() { return _unsent.ToList(); }

        public IList<string> GetHistoryWorkOrders() { return _history.Select(r => r.WorkOrder).Distinct().OrderByDescending(w => w).ToList(); }

        public IList<ScanRecord> QueryHistory(HistoryQuery query) { return _history.Where(query.Matches).OrderByDescending(r => r.Time).ToList(); }

        // ── 샘플 생성 ─────────────────────────────────────────────────────
        // 지금 진행 중인 WO-…-014: 12슬롯 OK, 슬롯 08은 직전 스캔이 불일치로 거부된 상태(대기 유지).
        private SetupSession BuildCurrentSession()
        {
            FeederList list = _lists[ModelA];
            const string op = "EMP-31207";
            DateTime day = _today;
            var events = new[]
            {
                new object[] { 1, "RL-RES-0402-103J-331205", new TimeSpan(8, 12, 41) },
                new object[] { 2, "RL-RES-0402-472J-331877", new TimeSpan(8, 13, 20) },
                new object[] { 3, "RL-RES-0603-102F-390417", new TimeSpan(8, 14, 5) },     // 보류 거부
                new object[] { 3, "RL-RES-0603-102F-390422", new TimeSpan(8, 14, 48) },
                new object[] { 5, "RL-CAP-0603-225K-402718", new TimeSpan(8, 15, 30) },
                new object[] { 6, "RL-CAP-0402-105K-410022", new TimeSpan(8, 16, 19) },    // 잔량 500
                new object[] { 7, "RL-LED-0603-GRN-288104", new TimeSpan(8, 17, 2) },
                new object[] { 10, "RL-IC-QFN32-7730-502444", new TimeSpan(8, 18, 40) },   // MSL 초과 거부
                new object[] { 10, "RL-IC-QFN32-7730-502318", new TimeSpan(8, 19, 15) },
                new object[] { 11, "RL-DIO-SOD123-B5819-175533", new TimeSpan(8, 20, 3) },
                new object[] { 12, "RL-CAP-0805-106K-227315", new TimeSpan(8, 20, 51) },   // 잔량 경고
                new object[] { 13, "RL-RES-0402-000J-310946", new TimeSpan(8, 21, 30) },
                new object[] { 14, "RL-TR-SOT23-2N7002-264081", new TimeSpan(8, 22, 24) },
                new object[] { 16, "RL-IC-SOP8-LM358-318877", new TimeSpan(8, 23, 17) },
                new object[] { 8, "RL-CAP-0402-105K-410088", new TimeSpan(8, 24, 2) },    // 슬롯 06 부품 → 불일치 거부
            };
            var scans = new List<ScanRecord>();
            var fills = new Dictionary<int, SlotFill>();
            foreach (object[] e in events)
            {
                int slot = (int)e[0];
                string barcode = (string)e[1];
                DateTime at = day + (TimeSpan)e[2];
                ReelInfo reel = GetReel(barcode);
                ScanRecord rec = Record(_currentWorkOrder, list, slot, barcode, reel, at, op, "");
                _history.Add(rec);
                scans.Insert(0, rec);
                if (rec.Accepted) fills[slot] = new SlotFill(slot, barcode, reel, at);
            }
            return new SetupSession(_currentWorkOrder, list, op, fills.Values.OrderBy(f => f.Slot).ToList(), scans, false, "");
        }

        // 완료된 작업 지시 하나: 사용 슬롯 순서대로 OK, 사이사이에 거부(불일치·보류·MSL 초과)와 마지막 미사용 슬롯 오삽 한 건.
        private void AddSetup(string wo, int dayOffset, TimeSpan start, string model, string op, string sup)
        {
            FeederList list = _lists[model];
            DateTime t = _today.AddDays(dayOffset) + start;
            FeederSlot[] used = list.Slots.Where(s => s.Used).ToArray();
            int seed = int.Parse(wo.Substring(wo.Length - 3));
            for (int k = 0; k < used.Length; k++)
            {
                FeederSlot s = used[k];
                if ((k + seed) % 4 == 3)   // 옆 슬롯 부품 릴을 꽂음 → 불일치
                {
                    FeederSlot other = used[(k + 1) % used.Length];
                    t = t.AddSeconds(29 + (k * 11 + seed) % 23);
                    string wrong = "RL-" + other.PartNo + "-" + (200000 + (k * 7919 + seed * 104729) % 700000);
                    _history.Add(Record(wo, list, s.Slot, wrong, GetReel(wrong), t, op, sup));
                }
                else if ((k + seed) % 6 == 4)   // 품질 보류 릴
                {
                    t = t.AddSeconds(27 + (k * 13 + seed) % 19);
                    string hold = "RL-" + s.PartNo + "-" + (300000 + (k * 6151 + seed * 7919) % 600000);
                    _history.Add(Record(wo, list, s.Slot, hold, new ReelInfo(s.PartNo, 1500, 0, 0, true), t, op, sup));
                }
                else if (s.PartNo.StartsWith("IC-") && (k + seed) % 3 == 0)   // MSL 3 노출 시간 초과
                {
                    t = t.AddSeconds(31 + (k * 5 + seed) % 17);
                    string exposed = "RL-" + s.PartNo + "-" + (400000 + (k * 4937 + seed * 6151) % 500000);
                    _history.Add(Record(wo, list, s.Slot, exposed, new ReelInfo(s.PartNo, 1200, 3, 169.2 + k % 4 * 0.8, false), t, op, sup));
                }
                t = t.AddSeconds(33 + (k * 17 + seed * 3) % 41);
                string good = "RL-" + s.PartNo + "-" + (100000 + (s.Slot * 7919 + seed * 104729) % 800000);
                _history.Add(Record(wo, list, s.Slot, good, GetReel(good), t, op, sup));
            }
            FeederSlot unusedSlot = list.Slots.FirstOrDefault(s => !s.Used);
            if (unusedSlot != null)
            {
                t = t.AddSeconds(26);
                string spare = "RL-" + used[0].PartNo + "-" + (500000 + seed * 3571);
                _history.Add(Record(wo, list, unusedSlot.Slot, spare, GetReel(spare), t, op, sup));
            }
        }

        private static ScanRecord Record(string wo, FeederList list, int slot, string barcode, ReelInfo reel, DateTime at, string op, string sup)
        {
            JudgeResult r = ReelJudge.Judge(list, slot, reel);
            return new ScanRecord(at, wo, list.Model, slot, barcode, reel == null ? "" : reel.PartNo, r.Verdict, r.Reason, op, sup);
        }
    }
}
