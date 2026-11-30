using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 모델 MB-A720, 사용 슬롯 16개(4·9·15·20 미사용).
    /// 시험용 릴 바코드 예: 슬롯 8 정상 = RL-IC-SOP08-2451-000460-2500, 잔량 경고 = RL-RES-0603-4701F-000533-480.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly Regex ReelPattern = new Regex(@"^RL-(.+)-(\d{6})-(\d+)$");
        private readonly List<SetupRecord> _records = new List<SetupRecord>();

        public SampleMainViewSource()
        {
            DateTime t = DateTime.Today.AddHours(9).AddMinutes(12);
            Add(ref t, 41, 1, "RL-CAP-0402-104K-000812-4000", ScanResult.Ok, "김도현");
            Add(ref t, 67, 2, "RL-RES-0603-1001F-000255-5000", ScanResult.Ok, "김도현");
            Add(ref t, 53, 3, "RL-IC-QFN32-7730-000377-1800", ScanResult.Ok, "김도현");          // 노출 168.0 h = 한도와 같음 → OK
            Add(ref t, 38, 5, "RL-CAP-0402-224K-000904-3200", ScanResult.LowQuantity, "김도현");   // 잔량 320 개
            Add(ref t, 82, 6, "RL-RES-0603-4701F-000118-2400", ScanResult.Ok, "박서연");
            Add(ref t, 49, 7, "RL-CAP-0603-105K-000631-3000", ScanResult.Ok, "박서연");
            Add(ref t, 71, 8, "RL-IC-SOP08-2451-000451-2500", ScanResult.MslExpired, "박서연");    // 노출 170.5 h
            Add(ref t, 36, 8, "RL-CAP-0402-102K-000297-4500", ScanResult.Mismatch, "박서연");      // 슬롯 11 부품
        }

        private void Add(ref DateTime t, int gapSeconds, int slot, string barcode, ScanResult result, string worker)
        {
            t = t.AddSeconds(gapSeconds);
            _records.Add(new SetupRecord(t, slot, barcode, FindReel(barcode).PartCode, result, worker));
        }

        public string ModelName { get { return "MB-A720"; } }
        public string OperatorName { get { return "박서연"; } }

        public IList<FeederSlotSpec> GetFeederList()
        {
            return new List<FeederSlotSpec>
            {
                new FeederSlotSpec(1, true, "CAP-0402-104K", "적층 세라믹 커패시터 100 nF"),
                new FeederSlotSpec(2, true, "RES-0603-1001F", "칩 저항 1 kΩ 1 %"),
                new FeederSlotSpec(3, true, "IC-QFN32-7730", "MCU QFN32"),
                new FeederSlotSpec(4, false, "", ""),
                new FeederSlotSpec(5, true, "CAP-0402-224K", "적층 세라믹 커패시터 220 nF"),
                new FeederSlotSpec(6, true, "RES-0603-4701F", "칩 저항 4.7 kΩ 1 %"),
                new FeederSlotSpec(7, true, "CAP-0603-105K", "적층 세라믹 커패시터 1 µF"),
                new FeederSlotSpec(8, true, "IC-SOP08-2451", "연산 증폭기 SOP8"),
                new FeederSlotSpec(9, false, "", ""),
                new FeederSlotSpec(10, true, "RES-0402-1002F", "칩 저항 10 kΩ 1 %"),
                new FeederSlotSpec(11, true, "CAP-0402-102K", "적층 세라믹 커패시터 1 nF"),
                new FeederSlotSpec(12, true, "IC-QFN48-5502", "PMIC QFN48"),
                new FeederSlotSpec(13, true, "LED-0603-GRN1", "녹색 LED 0603"),
                new FeederSlotSpec(14, true, "RES-0603-2202F", "칩 저항 22 kΩ 1 %"),
                new FeederSlotSpec(15, false, "", ""),
                new FeederSlotSpec(16, true, "CAP-0805-106M", "적층 세라믹 커패시터 10 µF"),
                new FeederSlotSpec(17, true, "DIO-SOD123-4148", "스위칭 다이오드 SOD123"),
                new FeederSlotSpec(18, true, "IC-SOT23-3302", "LDO 3.3 V SOT23"),
                new FeederSlotSpec(19, true, "RES-0402-3301F", "칩 저항 3.3 kΩ 1 %"),
                new FeederSlotSpec(20, false, "", ""),
            };
        }

        public IList<SetupRecord> GetRecords() { return new List<SetupRecord>(_records); }

        public ReelInfo FindReel(string reelBarcode)
        {
            Match m = ReelPattern.Match(reelBarcode ?? "");
            if (!m.Success) return null;
            string code = m.Groups[1].Value, reelNo = m.Groups[2].Value;
            int qty;
            if (!int.TryParse(m.Groups[3].Value, out qty)) return null;
            double? exposure = null;
            if (code.StartsWith("IC-", StringComparison.Ordinal))   // MSL 3 부품: 노출 시간은 릴 정보에서 받는다(샘플 값)
                exposure = reelNo == "000377" ? 168.0 : reelNo == "000451" ? 170.5 : 6.5 + int.Parse(reelNo) % 60;
            return new ReelInfo(reelBarcode, code, reelNo, qty, exposure);
        }

        public void SaveRecord(SetupRecord record) { _records.Add(record); }

        public void CompleteSetup(string foremanBadge, int okSlots) { }
    }
}
