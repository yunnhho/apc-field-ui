using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmtFeederVerify.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 피더 리스트·릴 정보·이력이 서로 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        public const string SampleWo = "WO-261130-014";
        private static readonly string[] Parts =
        {
            "CAP-0402-105K|MLCC 0402 1uF 10%", "RES-0402-103J|칩저항 0402 10kΩ 5%", "CAP-0603-225K|MLCC 0603 2.2uF 10%", "",
            "RES-0402-472J|칩저항 0402 4.7kΩ 5%", "RES-0402-102J|칩저항 0402 1kΩ 5%", "DIO-SOD123-4148|스위칭 다이오드 SOD123", "CAP-0402-104K|MLCC 0402 100nF 10%", "",
            "IC-QFN32-7730|MCU QFN32 32bit", "IC-SOP8-2310|전원 IC SOP8", "LED-0603-GRN|LED 0603 녹색", "TR-SOT23-2222|트랜지스터 SOT23 NPN",
            "IND-0603-10UH|인덕터 0603 10uH", "", "CON-FPC-24P|FPC 커넥터 24핀", "RES-0603-100K|칩저항 0603 100kΩ 1%", "XTL-3225-16M|크리스털 3225 16MHz",
            "CAP-0402-224K|MLCC 0402 220nF 10%", ""
        };

        public string WorkerId { get { return "EMP-31207"; } }
        public string LineName { get { return "SMT 2라인"; } }

        public FeederList GetFeederList(string wo)
        {
            if (wo != SampleWo && !wo.StartsWith("WO-2611")) return null;
            var slots = new List<SlotSpec>();
            for (int i = 0; i < Parts.Length; i++)
            {
                var p = Parts[i].Split('|');
                slots.Add(p.Length == 2 ? new SlotSpec(i + 1, p[0], p[1], true) : new SlotSpec(i + 1, "", "", false));
            }
            return new FeederList(wo, "MB-A720", slots);
        }

        public ReelInfo GetReel(string reelBarcode)
        {
            int cut = reelBarcode.LastIndexOf('-');
            if (!reelBarcode.StartsWith("RL-") || cut < 4) return null;
            string part = reelBarcode.Substring(3, cut - 3);
            int serial;
            int.TryParse(reelBarcode.Substring(cut + 1), NumberStyles.None, CultureInfo.InvariantCulture, out serial);
            switch (reelBarcode)
            {
                case "RL-RES-0402-472J-410052": return new ReelInfo(part, 480, 0, 0, false);
                case "RL-RES-0402-102J-410377": return new ReelInfo(part, 500, 0, 0, false);
                case "RL-IC-QFN32-7730-512208": return new ReelInfo(part, 1820, 3, 168.0, false);
                case "RL-IC-QFN32-7730-512219": return new ReelInfo(part, 2400, 3, 171.4, false);
                case "RL-IC-SOP8-2310-620114": return new ReelInfo(part, 900, 2, 40.5, true);
            }
            return new ReelInfo(part, 1500 + serial % 7 * 350, 0, 0, false);
        }

        public bool IsMounterRunning() { return false; }

        // 샘플 MES 권한 조회 결과: 반장 권한이 있는 사원증
        private static readonly string[] ForemanIds = { "EMP-91202", "EMP-91203" };

        public bool HasForemanRole(string empBarcode)
        {
            return Array.IndexOf(ForemanIds, empBarcode) >= 0;
        }

        public void SetProductionPermit(bool on) { /* PLC M200 쓰기 자리 */ }

        public bool SaveSetupResult(SetupResult result) { return true; /* MES POST 자리 */ }

        public IList<string> GetRestoredScans()
        {
            return new[]
            {
                SampleWo,
                "FS-01", "RL-CAP-0402-105K-221047", "FS-02", "RL-RES-0402-103J-330915", "FS-03", "RL-CAP-0603-225K-118403",
                "FS-05", "RL-RES-0402-472J-410052", "FS-06", "RL-RES-0402-102J-410377", "FS-07", "RL-DIO-SOD123-4148-205561",
                "FS-08", "RL-CAP-0402-104K-318204", "FS-10", "RL-IC-QFN32-7730-512208",
                "FS-11", "RL-LED-0603-GRN-733015"
            };
        }

        public IList<HistoryRecord> GetHistory(DateTime from, DateTime to)
        {
            var rows = new List<HistoryRecord>();
            var list = GetFeederList(SampleWo);
            int[] unused = { 4, 9, 15, 20 };
            for (var day = to.Date; day >= from.Date; day = day.AddDays(-1))
            {
                int d = (int)(DateTime.Today - day).TotalDays;
                string wo = "WO-" + day.ToString("yyMMdd", CultureInfo.InvariantCulture) + "-0" + (11 + d % 5);
                var at = day.AddHours(6).AddMinutes(10 + d * 7 % 23);
                for (int k = 0; k < 8; k++)
                {
                    at = at.AddMinutes(11 + (k * 7 + d * 3) % 17).AddSeconds((k * 13 + d * 5) % 47);
                    int slot = (k * 5 + d * 3) % 20 + 1;
                    int code = (d * 9 + k) % 13;
                    string verdict = FeederJudge.VerdictOk, reason = "";
                    bool warn = false;
                    if (code != 3) while (!list.Get(slot).Used) slot = slot % 20 + 1;   // OK·경고·그 밖의 거부는 사용 슬롯에서만
                    var spec = list.Get(slot);
                    string part = spec.PartNo;
                    if (code == 3) { slot = unused[(d + k) % 4]; spec = list.Get(slot); part = list.Get(slot % 20 + 1).PartNo; verdict = FeederJudge.VerdictUnused; reason = "미사용 슬롯"; }
                    else if (code == 5 || code == 10)
                    {
                        var other = list.Get((slot + 4) % 20 + 1);
                        if (!other.Used) other = list.Get(1);
                        part = other.PartNo; verdict = FeederJudge.VerdictMismatch; reason = "슬롯 " + other.Slot.ToString("00") + " 부품";
                    }
                    else if (code == 7) { slot = 10; part = "IC-QFN32-7730"; verdict = FeederJudge.VerdictMsl; reason = "노출 " + FeederJudge.Hours(168.2 + d * 0.7) + " h (상한 168.0)"; }
                    else if (code == 11) { slot = 11; part = "IC-SOP8-2310"; verdict = FeederJudge.VerdictHold; reason = "품질 보류 릴"; }
                    else if (code == 1 && d % 2 == 0) { warn = true; reason = "잔량 " + (310 + d * 17 + k * 9) + "개 (500 미만)"; }
                    string reel = "RL-" + part + "-" + (200000 + (d * 9791 + k * 3127) % 799999).ToString("000000");
                    rows.Add(new HistoryRecord(at, wo, "MB-A720", slot, reel, part, verdict, warn, reason, "EMP-31207",
                        k == 7 && verdict == FeederJudge.VerdictOk ? "EMP-9120" + (2 + d % 2) : ""));
                }
            }
            rows.Sort((a, b) => b.At.CompareTo(a.At));
            return rows;
        }
    }
}
