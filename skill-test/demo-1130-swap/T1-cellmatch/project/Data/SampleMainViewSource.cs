using System.Collections.Generic;
using System.Linq;

namespace CellMatchStack.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 1~7번 OK(4번 전압·5번 저항은 허용 경계값), 8번은 내부저항 편차로 거부.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string Prefix = "CL-261130-";
        private int _moduleNo = 42;

        // 번호 400+n: 전압(0.1 mV), 내부저항(0.01 mΩ)
        private static readonly int[][] Cells =
        {
            new[] { 401, 36482, 102 },   // 기준 셀
            new[] { 402, 36497, 103 },
            new[] { 403, 36455, 100 },
            new[] { 404, 36532, 105 },   // 전압 편차 +5.0 mV (경계 OK)
            new[] { 405, 36441, 107 },   // 저항 편차 +0.05 mΩ (경계 OK)
            new[] { 406, 36470, 99 },
            new[] { 407, 36511, 102 },
            new[] { 408, 36489, 110 },   // 저항 편차 +0.08 mΩ → 거부
            new[] { 409, 36476, 101 },
            new[] { 410, 36503, 104 },
            new[] { 411, 36468, 98 },
            new[] { 412, 36529, 106 },
            new[] { 413, 36491, 103 },
            new[] { 414, 36459, 100 },
            new[] { 415, 36507, 102 },
            new[] { 416, 36480, 105 },
            new[] { 417, 36733, 101 },   // 전압 상한 초과
        };

        public string ModuleSerial { get { return "MD-261130-" + _moduleNo.ToString("0000"); } }

        public CellMeasure[] GetStackedCells()
        {
            return Cells.Take(8).Select(ToMeasure).ToArray();
        }

        public CellMeasure FindCell(string cellId)
        {
            var c = Cells.FirstOrDefault(x => Prefix + x[0].ToString("000000") == cellId);
            return c == null ? null : ToMeasure(c);
        }

        public void ConfirmModule(string moduleSerial, string operatorBadge, string[] cellIds)
        {
            _moduleNo++;   // 실제로는 MES에 기록
        }

        private static CellMeasure ToMeasure(int[] c)
        {
            return new CellMeasure(Prefix + c[0].ToString("000000"), c[1], c[2]);
        }
    }
}
