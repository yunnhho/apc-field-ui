using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 기준 셀 3.652 V · 0.98 mΩ, 3번 셀은 전압 편차 -5.0 mV(경계), 6번 셀은 +8.0 mV(거부).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private int _moduleNo = 17;

        public string ModuleSerial { get { return "MD-261202-" + _moduleNo.ToString("0000"); } }

        public IList<CellScan> ScannedCells
        {
            get
            {
                return new List<CellScan>
                {
                    new CellScan("CL-261201-004101", 3.652m, 0.98m),
                    new CellScan("CL-261201-004102", 3.655m, 1.01m),
                    new CellScan("CL-261201-004103", 3.647m, 1.03m),
                    new CellScan("CL-261201-004104", 3.650m, 0.95m),
                    new CellScan("CL-261201-004105", 3.657m, 1.00m),
                    new CellScan("CL-261201-004106", 3.660m, 0.99m)
                };
            }
        }

        // 샘플: 아는 셀 외에는 ID에서 만든 값을 준다(스캐너 시험용). 실제는 검사 이력 조회.
        public CellScan FindCell(string cellId)
        {
            foreach (CellScan known in ScannedCells)
                if (known.CellId == cellId) return known;
            int sum = 0;
            foreach (char c in cellId) sum += c;
            return new CellScan(cellId, 3.645m + (sum % 12) / 1000m, 0.95m + (sum % 9) / 100m);
        }

        public string ConfirmModule(string moduleSerial, string badge, int cellCount, decimal maxDeviationMv)
        {
            _moduleNo++;
            return ModuleSerial;
        }
    }
}
