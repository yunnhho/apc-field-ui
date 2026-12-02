using System;
using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>render용 장면. Normal = 운전 중, Empty = 근무 시작 직후, Overflow = 긴 이름·큰 수, Offline = PLC·SAP 끊김.</summary>
    internal enum SampleScene { Normal, Empty, Overflow, Offline }

    /// <summary>화면 확인·render용 샘플 데이터. 스캔해 볼 수 있는 셀 ID는 Catalog에 있다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string LongProduct = "NCM811 파우치 12S 고에너지 밀도 배터리 모듈 (북미향 BEV 플랫폼 C 후면 팩용 Rev.B-2026 시험 양산)";
        private static readonly DateTime Day = new DateTime(2026, 12, 2);
        private static readonly Dictionary<string, CellMeasurement> Catalog = BuildCatalog();

        private readonly SampleScene _scene;

        public SampleMainViewSource() : this(SampleScene.Normal) { }

        public SampleMainViewSource(SampleScene scene)
        {
            _scene = scene;
        }

        public string ModuleSerial { get { return "MD-261202-0057"; } }

        public string ProductName { get { return _scene == SampleScene.Overflow ? LongProduct : "NCM 파우치 12S 모듈 A형"; } }

        public bool PlcConnected { get { return _scene != SampleScene.Offline; } }

        public bool SapConnected { get { return _scene != SampleScene.Offline; } }

        public ScanRecord[] ScanHistory()
        {
            switch (_scene)
            {
                case SampleScene.Empty: return new ScanRecord[0];
                case SampleScene.Offline: return Take(5);
                case SampleScene.Overflow: return OverflowHistory();
                default: return Take(8);   // 7장 OK + 8번째 거부(마지막 스캔)
            }
        }

        public CellMeasurement FindCell(string cellId)
        {
            CellMeasurement m;
            return Catalog.TryGetValue(cellId, out m) ? m : null;
        }

        public bool SaveStack(string moduleSerial, string operatorBadge, int cellCount, decimal maxVoltageDevMv, decimal maxResistanceDev)
        {
            return true;
        }

        // 기준 셀 3.6523 V · 0.98 mΩ. 4번은 전압 +5.0 mV·저항 -0.05(두 경계 모두 OK), 7번은 저항 +0.05(경계 OK), 8번은 전압 +6.6 mV(거부).
        private static readonly string[] HistoryTimes = { "13:41:07", "13:42:15", "13:43:02", "13:44:31", "13:45:12", "13:46:48", "13:47:23", "13:48:09" };

        private static ScanRecord[] Take(int count)
        {
            var list = new List<ScanRecord>();
            for (int i = 0; i < count; i++)
            {
                string id = "CL-261202-" + (412 + i).ToString("000000");
                list.Add(new ScanRecord(id, Catalog[id], Day.Add(TimeSpan.Parse(HistoryTimes[i]))));
            }
            return list.ToArray();
        }

        // 11장 OK + 12번째 셀이 모든 값이 넘침(999999, 전압·저항 크게 벗어남)
        private static ScanRecord[] OverflowHistory()
        {
            decimal[] volts = { 3.6523m, 3.6551m, 3.6490m, 3.6571m, 3.6508m, 3.6530m, 3.6497m, 3.6544m, 3.6512m, 3.6560m, 3.6502m };
            decimal[] ohms = { 0.98m, 1.00m, 0.95m, 1.02m, 0.99m, 1.03m, 0.97m, 1.00m, 0.94m, 1.01m, 0.98m };
            var list = new List<ScanRecord>();
            for (int i = 0; i < volts.Length; i++)
                list.Add(new ScanRecord("CL-261202-" + (401 + i * 3).ToString("000000"), new CellMeasurement(volts[i], ohms[i]), Day.AddHours(14).AddMinutes(2 + i).AddSeconds(i * 7 % 23)));
            list.Add(new ScanRecord("CL-261202-999999", new CellMeasurement(9.9990m, 99.99m), Day.AddHours(14).AddMinutes(15).AddSeconds(41)));
            return list.ToArray();
        }

        private static Dictionary<string, CellMeasurement> BuildCatalog()
        {
            var d = new Dictionary<string, CellMeasurement>();
            Add(d, 412, 3.6523m, 0.98m);
            Add(d, 413, 3.6558m, 0.99m);
            Add(d, 414, 3.6481m, 1.01m);
            Add(d, 415, 3.6573m, 0.93m);
            Add(d, 416, 3.6504m, 1.02m);
            Add(d, 417, 3.6531m, 0.97m);
            Add(d, 418, 3.6496m, 1.03m);
            Add(d, 419, 3.6589m, 1.00m);   // 편차 거부
            // 이어서 스캔해 볼 셀
            Add(d, 420, 3.6520m, 0.99m);
            Add(d, 421, 3.6610m, 0.98m);   // 전압 편차 거부
            Add(d, 422, 3.6540m, 1.25m);   // 저항 상한 초과 거부
            Add(d, 423, 3.5950m, 1.00m);   // 전압 하한 미만 거부
            Add(d, 424, 3.6500m, 1.00m);
            Add(d, 425, 3.6560m, 1.00m);
            Add(d, 426, 3.6495m, 1.01m);
            Add(d, 427, 3.6530m, 0.99m);
            Add(d, 428, 3.6515m, 0.97m);
            Add(d, 429, 3.6550m, 1.02m);
            Add(d, 430, 3.6508m, 0.96m);
            return d;
        }

        private static void Add(Dictionary<string, CellMeasurement> d, int seq, decimal volt, decimal ohm)
        {
            d["CL-261202-" + seq.ToString("000000")] = new CellMeasurement(volt, ohm);
        }
    }
}
