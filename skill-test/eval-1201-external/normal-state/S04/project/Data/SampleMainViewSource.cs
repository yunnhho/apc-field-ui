using System;
using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 7장 쌓고 8번째 셀이 거부된 상태로 시작한다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly CellMeasurement[] Cells =
        {
            // 이미 쌓은 7장: 1번이 기준 셀(3.652 V · 1.02 mΩ). 4번은 전압 편차 +5.0 mV, 5번은 저항 편차 -0.05 mΩ(경계, OK)
            new CellMeasurement("CL-261201-000412", 3.652m, 1.02m),
            new CellMeasurement("CL-261201-000413", 3.654m, 1.00m),
            new CellMeasurement("CL-261201-000409", 3.649m, 1.04m),
            new CellMeasurement("CL-261201-000418", 3.657m, 1.05m),
            new CellMeasurement("CL-261201-000421", 3.650m, 0.97m),
            new CellMeasurement("CL-261201-000415", 3.653m, 1.03m),
            new CellMeasurement("CL-261201-000420", 3.648m, 1.01m),
            // 8번째로 스캔해 거부된 셀(전압 편차 +6.0 mV)
            new CellMeasurement("CL-261201-000425", 3.658m, 1.04m),
            // 이어서 스캔해 볼 수 있는 셀: 매칭 OK 3장(432는 전압 편차 -5.0 mV 경계) / 저항 편차 초과 / 전압 범위 밖 / 저항 범위 밖
            new CellMeasurement("CL-261201-000426", 3.651m, 1.01m),
            new CellMeasurement("CL-261201-000427", 3.655m, 1.06m),
            new CellMeasurement("CL-261201-000428", 3.653m, 1.09m),
            new CellMeasurement("CL-261201-000430", 3.712m, 1.03m),
            new CellMeasurement("CL-261201-000431", 3.652m, 1.26m),
            new CellMeasurement("CL-261201-000432", 3.647m, 1.00m),
        };

        public string ModuleSerial { get { return "MD-261201-0007"; } }

        public IList<ScanRecord> LoadScans()
        {
            var at = new DateTime(2026, 12, 1, 9, 41, 12);
            int[] gapSeconds = { 0, 38, 44, 31, 52, 36, 41, 47 };   // 스캔 간격을 제각각으로
            var scans = new List<ScanRecord>();
            for (int i = 0; i < 7; i++)   // normal-state: 거부 셀 없이 7장
            {
                at = at.AddSeconds(gapSeconds[i]);
                scans.Add(new ScanRecord(Cells[i].CellId, at));
            }
            return scans;
        }

        public CellMeasurement FindCell(string cellId)
        {
            foreach (var cell in Cells)
                if (cell.CellId == cellId) return cell;
            return null;
        }

        public void ConfirmModule(string moduleSerial, string operatorBadge)
        {
            // 샘플: 저장하지 않는다. 실제 구현은 생산 이력 DB에 적층 확정을 남긴다.
        }
    }
}
