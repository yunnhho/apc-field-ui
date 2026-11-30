using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 진행 중 셋업(WO-261130-014 · MB-A720)은 스캔 목록을 FeederRules로 되풀이해
    /// 이력까지 만든다 — 화면 표와 이력이 같은 판정에서 나온다.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string TodayWo = "WO-261130-014";
        private const string ModelA720 = "MB-A720";
        private const string Operator = "EMP-31207";
        private static readonly Regex ReelPart = new Regex(@"^RL-(?<part>[A-Z0-9-]+)-\d{6}$");

        // MB-A720: 사용 16, 미사용 4·9·15·20
        private static readonly FeederList A720 = new FeederList(ModelA720, new[]
        {
            new FeederSlot(1, "CAP-0402-104K", "MLCC 0402 100nF 10%", true),
            new FeederSlot(2, "CAP-0402-105K", "MLCC 0402 1uF 10%", true),
            new FeederSlot(3, "RES-0402-10K", "저항 0402 10kΩ 1%", true),
            new FeederSlot(4, "", "", false),
            new FeederSlot(5, "RES-0402-1K", "저항 0402 1kΩ 1%", true),
            new FeederSlot(6, "RES-0603-100R", "저항 0603 100Ω 1%", true),
            new FeederSlot(7, "CAP-0603-225K", "MLCC 0603 2.2uF 10%", true),
            new FeederSlot(8, "CAP-0805-106K", "MLCC 0805 10uF 10%", true),
            new FeederSlot(9, "", "", false),
            new FeederSlot(10, "LED-0603-GRN", "LED 0603 녹색", true),
            new FeederSlot(11, "IC-QFN32-7730", "MCU QFN32", true),
            new FeederSlot(12, "IC-SOP8-2210", "Op-Amp SOP8", true),
            new FeederSlot(13, "DIO-SOD123-SS14", "다이오드 SOD-123", true),
            new FeederSlot(14, "TR-SOT23-2N7002", "MOSFET SOT-23", true),
            new FeederSlot(15, "", "", false),
            new FeederSlot(16, "IND-0603-10UH", "인덕터 0603 10uH", true),
            new FeederSlot(17, "CAP-0402-103K", "MLCC 0402 10nF 10%", true),
            new FeederSlot(18, "RES-0402-4K7", "저항 0402 4.7kΩ 1%", true),
            new FeederSlot(19, "CON-FPC-24P", "FPC 커넥터 24핀", true),
            new FeederSlot(20, "", "", false),
        });

        // 개별 릴 정보(경계값·거부 사유). 이 목록에 없는 릴은 바코드의 부품 코드로 만든 정상 릴.
        private static readonly Dictionary<string, ReelInfo> SpecialReels = new Dictionary<string, ReelInfo>
        {
            { Reel("RES-0402-10K", "318240"), new ReelInfo("RES-0402-10K", 320, 0, 0, false) },        // 잔량 경고
            { Reel("CAP-0603-225K", "318390"), new ReelInfo("CAP-0603-225K", 2400, 0, 0, true) },       // 품질 보류
            { Reel("IC-QFN32-7730", "318507"), new ReelInfo("IC-QFN32-7730", 1650, 3, 168.1, false) },  // 노출 시간 초과
            { Reel("IC-QFN32-7730", "318522"), new ReelInfo("IC-QFN32-7730", 1820, 3, 151.6, false) },
            { Reel("IC-SOP8-2210", "318530"), new ReelInfo("IC-SOP8-2210", 960, 3, 168.0, false) },     // 상한과 같음 = 사용 가능
            { Reel("DIO-SOD123-SS14", "318548"), new ReelInfo("DIO-SOD123-SS14", 500, 0, 0, false) },   // 기준과 같음 = 정상
        };

        // 샘플 MES 권한 조회 결과: 반장 권한이 있는 사원증
        private static readonly string[] SupervisorBadges = { "EMP-90022", "EMP-90114" };

        private readonly List<SetupRecord> _history = new List<SetupRecord>();
        private readonly SetupSession _session;

        public SampleMainViewSource()
        {
            DateTime today = DateTime.Today;
            AddOlderRecords(today);

            var scans = new List<ScanPair>();
            DateTime at = today.AddHours(9).AddMinutes(41);
            int[] gaps = { 23, 41, 37, 29, 52, 31, 66, 34, 58, 27, 44, 71, 36, 49, 25, 62 };
            int g = 0;
            foreach (var p in SampleScans())
            {
                at = at.AddSeconds(gaps[g++ % gaps.Length]);
                var scan = new ScanPair(p.Slot, p.ReelBarcode, at);
                scans.Add(scan);
                var info = GetReel(scan.ReelBarcode);
                var v = FeederRules.Judge(A720, scan.Slot, info);
                _history.Add(new SetupRecord(at, TodayWo, ModelA720, scan.Slot, scan.ReelBarcode, info.PartNo,
                    v.Result, v.LowRemain, v.Reason, Operator, ""));
            }
            _session = new SetupSession(TodayWo, scans.ToArray());
        }

        public string OperatorId { get { return Operator; } }

        public bool IsMounterRunning() { return false; }

        public FeederList GetFeederList(string workOrder)
        {
            return workOrder == TodayWo || workOrder.StartsWith("WO-2611") ? A720 : null;
        }

        public ReelInfo GetReel(string reelBarcode)
        {
            ReelInfo info;
            if (SpecialReels.TryGetValue(reelBarcode, out info)) return info;
            var m = ReelPart.Match(reelBarcode);
            if (!m.Success) return null;
            string part = m.Groups["part"].Value;
            int remain = 900 + int.Parse(reelBarcode.Substring(reelBarcode.Length - 3)) * 7 % 3100;
            return new ReelInfo(part, remain, part.StartsWith("IC-") ? 3 : 0, part.StartsWith("IC-") ? 96.4 : 0, false);
        }

        public SetupSession GetCurrentSession() { return _session; }

        public bool IsSupervisor(string badge) { return SupervisorBadges.Contains(badge); }

        public void AddRecord(SetupRecord record) { _history.Add(record); }

        public void ResetPermit() { }

        public bool CompleteSetup(string workOrder, string model, SetupRecord[] slotResults, string supervisor) { return true; }

        public SetupRecord[] QueryHistory(DateTime from, DateTime to, string workOrder, int slot, ScanResult? result)
        {
            return _history
                .Where(r => r.Time.Date >= from.Date && r.Time.Date <= to.Date
                    && (workOrder == null || r.WorkOrder == workOrder)
                    && (slot == 0 || r.Slot == slot)
                    && (result == null || r.Result == result.Value))
                .OrderByDescending(r => r.Time).ToArray();
        }

        public string[] WorkOrders()
        {
            return _history.Select(r => r.WorkOrder).Distinct().OrderByDescending(w => w).ToArray();
        }

        private static string Reel(string part, string no) { return "RL-" + part + "-" + no; }

        // 슬롯 → 릴 스캔 순서. 오삽·보류·미사용 슬롯·MSL 초과가 한 번씩 섞여 있고 마지막 스캔은 슬롯 08 오삽.
        private static IEnumerable<ScanPair> SampleScans()
        {
            var t = DateTime.MinValue;
            yield return new ScanPair(1, Reel("CAP-0402-104K", "318204"), t);
            yield return new ScanPair(2, Reel("CAP-0402-105K", "318211"), t);
            yield return new ScanPair(3, Reel("RES-0402-10K", "318240"), t);
            yield return new ScanPair(5, Reel("RES-0402-1K", "318262"), t);
            yield return new ScanPair(6, Reel("RES-0402-10K", "318275"), t);
            yield return new ScanPair(6, Reel("RES-0603-100R", "318301"), t);
            yield return new ScanPair(7, Reel("CAP-0603-225K", "318390"), t);
            yield return new ScanPair(7, Reel("CAP-0603-225K", "318412"), t);
            yield return new ScanPair(9, Reel("LED-0603-GRN", "318433"), t);
            yield return new ScanPair(10, Reel("LED-0603-GRN", "318433"), t);
            yield return new ScanPair(11, Reel("IC-QFN32-7730", "318507"), t);
            yield return new ScanPair(11, Reel("IC-QFN32-7730", "318522"), t);
            yield return new ScanPair(12, Reel("IC-SOP8-2210", "318530"), t);
            yield return new ScanPair(13, Reel("DIO-SOD123-SS14", "318548"), t);
            yield return new ScanPair(14, Reel("TR-SOT23-2N7002", "318561"), t);
            yield return new ScanPair(8, Reel("DIO-SOD123-SS14", "318930"), t);
        }

        // 지난 셋업(승인 완료) 이력 — 반장 열이 채워져 있다.
        private void AddOlderRecords(DateTime today)
        {
            const string opA = "EMP-30885", supA = "EMP-90114", supB = "EMP-90022";
            DateTime d = today.AddHours(7).AddMinutes(52);
            Old(d.AddSeconds(0), "WO-261130-011", "MB-C310", 1, "CAP-0402-104K", "317880", ScanResult.Ok, false, "", opA, supB);
            Old(d.AddSeconds(38), "WO-261130-011", "MB-C310", 2, "RES-0402-10K", "317915", ScanResult.Ok, false, "", opA, supB);
            Old(d.AddSeconds(95), "WO-261130-011", "MB-C310", 3, "IC-SOP8-2210", "317934", ScanResult.MslExceeded, false, "노출 시간 초과 172.3 h (상한 168.0)", opA, supB);
            Old(d.AddSeconds(131), "WO-261130-011", "MB-C310", 3, "IC-SOP8-2210", "317951", ScanResult.Ok, false, "", opA, supB);
            Old(d.AddSeconds(190), "WO-261130-011", "MB-C310", 4, "CAP-0603-225K", "317990", ScanResult.Ok, true, "잔량 부족 410개 (기준 500 이상)", opA, supB);
            Old(d.AddSeconds(244), "WO-261130-011", "MB-C310", 5, "LED-0603-GRN", "318015", ScanResult.Ok, false, "", opA, supB);
            Old(d.AddSeconds(301), "WO-261130-011", "MB-C310", 7, "RES-0402-1K", "318040", ScanResult.UnusedSlot, false, "미사용 슬롯 · 릴을 꽂을 수 없음", opA, supB);
            Old(d.AddSeconds(366), "WO-261130-011", "MB-C310", 6, "RES-0402-1K", "318040", ScanResult.Ok, false, "", opA, supB);

            Old(d.AddSeconds(412), "WO-261130-011", "MB-C310", 8, "CAP-0402-103K", "318066", ScanResult.Ok, false, "", opA, supB);
            Old(d.AddSeconds(468), "WO-261130-011", "MB-C310", 9, "RES-0603-100R", "318090", ScanResult.Ok, false, "", opA, supB);

            DateTime y = today.AddDays(-1).AddHours(14).AddMinutes(6);
            Old(y.AddSeconds(0), "WO-261129-027", ModelA720, 1, "CAP-0402-104K", "316402", ScanResult.Ok, false, "", opA, supA);
            Old(y.AddSeconds(46), "WO-261129-027", ModelA720, 2, "CAP-0402-104K", "316402", ScanResult.Mismatch, false, "슬롯 01 부품 · 요구 CAP-0402-105K", opA, supA);
            Old(y.AddSeconds(79), "WO-261129-027", ModelA720, 2, "CAP-0402-105K", "316455", ScanResult.Ok, false, "", opA, supA);
            Old(y.AddSeconds(133), "WO-261129-027", ModelA720, 3, "RES-0402-10K", "316470", ScanResult.Hold, false, "품질 보류 릴", opA, supA);
            Old(y.AddSeconds(172), "WO-261129-027", ModelA720, 3, "RES-0402-10K", "316488", ScanResult.Ok, false, "", opA, supA);
            Old(y.AddSeconds(240), "WO-261129-027", ModelA720, 5, "RES-0402-1K", "316511", ScanResult.Ok, false, "", opA, supA);
            Old(y.AddSeconds(293), "WO-261129-027", ModelA720, 8, "CAP-0805-106K", "316540", ScanResult.Ok, true, "잔량 부족 275개 (기준 500 이상)", opA, supA);
        }

        private void Old(DateTime time, string wo, string model, int slot, string part, string no, ScanResult result, bool low,
            string reason, string op, string sup)
        {
            _history.Add(new SetupRecord(time, wo, model, slot, Reel(part, no), part, result, low, reason, op, sup));
        }
    }
}
