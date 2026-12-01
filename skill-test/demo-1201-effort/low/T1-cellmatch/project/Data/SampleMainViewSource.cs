using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 쌓인 7장 + 자리 8의 거부 셀(전압 편차 +7.0 mV) 상태로 시작한다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        // 셀 ID → (전압 V, 내부저항 mΩ). 기준 셀 = CL-261201-004112 (3.652 V, 0.98 mΩ).
        // 004125 = 전압 편차 -5.0 mV(경계, OK), 004152 = +5.0 mV(경계, OK), 004131 = 저항 편차 +0.05 mΩ(경계, OK)
        private static readonly object[][] History =
        {
            new object[] { "CL-261201-004112", 3.652m, 0.98m },
            new object[] { "CL-261201-004118", 3.655m, 1.01m },
            new object[] { "CL-261201-004125", 3.647m, 0.95m },
            new object[] { "CL-261201-004131", 3.650m, 1.03m },
            new object[] { "CL-261201-004139", 3.654m, 0.99m },
            new object[] { "CL-261201-004146", 3.649m, 0.94m },
            new object[] { "CL-261201-004152", 3.657m, 1.00m },
            new object[] { "CL-261201-004160", 3.659m, 1.04m },   // +7.0 mV → 거부
            new object[] { "CL-261201-004167", 3.653m, 1.02m },
            new object[] { "CL-261201-004173", 3.651m, 0.97m },
            new object[] { "CL-261201-004181", 3.656m, 1.05m },
            new object[] { "CL-261201-004188", 3.648m, 0.96m },
            new object[] { "CL-261201-004194", 3.653m, 1.00m },
            new object[] { "CL-261201-004202", 3.703m, 1.01m },  // 전압 범위 밖
            new object[] { "CL-261201-004209", 3.652m, 1.31m },  // 저항 범위 밖
        };

        public string GetModuleSerial() { return "MD-261201-0007"; }

        public IList<StackedCell> GetInitialStack()
        {
            var stack = new List<StackedCell>();
            for (int i = 0; i < 8; i++)
                stack.Add(StackRules.Place(stack, (string)History[i][0], (decimal)History[i][1], (decimal)History[i][2]));
            return stack;
        }

        public bool TryGetMeasurement(string cellId, out CellMeasurement measurement)
        {
            foreach (object[] h in History)
                if ((string)h[0] == cellId) { measurement = new CellMeasurement((decimal)h[1], (decimal)h[2]); return true; }
            measurement = null;
            return false;
        }

        public string ConfirmStack(string moduleSerial, string employeeId, IList<StackedCell> stack) { return "MD-261201-0008"; }
    }
}
