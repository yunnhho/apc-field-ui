using System;
using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 처음 상태: 1~6번 OK(5.0 mV, 0.05 mΩ 경계 포함), 7번에 거부 셀이 남아 있음.
    /// 이어서 스캔해 볼 셀: 408~412(OK), 415·416(범위 밖), 417(저항 편차 초과).
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Day = new DateTime(2026, 11, 30);
        private readonly Dictionary<string, CellMeasurement> _history = new Dictionary<string, CellMeasurement>();
        private int _moduleNo = 7;

        public SampleMainViewSource()
        {
            Add(401, 3.652m, 1.02m);   // 기준 셀
            Add(402, 3.655m, 1.04m);
            Add(403, 3.657m, 1.05m);   // 전압 편차 +5.0 mV (경계, OK)
            Add(404, 3.649m, 0.98m);
            Add(405, 3.651m, 1.07m);   // 저항 편차 +0.05 mΩ (경계, OK)
            Add(406, 3.653m, 1.01m);
            Add(407, 3.660m, 1.03m);   // 전압 편차 +8.0 mV → 거부
            Add(408, 3.650m, 1.00m);
            Add(409, 3.654m, 1.06m);
            Add(410, 3.648m, 1.02m);
            Add(411, 3.656m, 0.99m);
            Add(412, 3.652m, 1.03m);
            Add(413, 3.651m, 1.00m);
            Add(414, 3.653m, 1.04m);
            Add(415, 3.712m, 1.00m);   // 전압 범위 밖
            Add(416, 3.652m, 1.25m);   // 저항 범위 밖
            Add(417, 3.652m, 1.10m);   // 저항 편차 +0.08 mΩ
        }

        public string GetModuleSerial() { return "MD-261130-" + _moduleNo.ToString("0000"); }

        public IList<ScanRecord> GetStackScans()
        {
            var at = new[] { new TimeSpan(10, 31, 8), new TimeSpan(10, 31, 49), new TimeSpan(10, 32, 41),
                new TimeSpan(10, 33, 12), new TimeSpan(10, 34, 3), new TimeSpan(10, 34, 36), new TimeSpan(10, 35, 20) };
            var list = new List<ScanRecord>();
            if (_moduleNo != 7) return list;   // 확정 뒤 새 모듈은 빈 지그
            for (int i = 0; i < at.Length; i++) list.Add(new ScanRecord(Id(401 + i), Day + at[i]));
            return list;
        }

        public CellMeasurement GetMeasurement(string cellId)
        {
            CellMeasurement m;
            return _history.TryGetValue(cellId, out m) ? m : null;
        }

        public void ConfirmModule(string moduleSerial, string employeeId, int cellCount, decimal maxDeviationMv)
        {
            _moduleNo++;   // 실제로는 생산 DB에 기록
        }

        private void Add(int n, decimal v, decimal r) { _history[Id(n)] = new CellMeasurement(Id(n), v, r); }
        private static string Id(int n) { return "CL-261130-" + n.ToString("000000"); }
    }
}
