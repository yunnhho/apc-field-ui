using System.Collections.Generic;

namespace RubberWeighing.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 생고무·카본블랙 확정, 오일 계량 중(LOT 스캔됨, 하한 경계값).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private readonly List<MaterialLine> _materials = new List<MaterialLine>
        {
            new MaterialLine("NBR", "생고무", 25.00m),
            new MaterialLine("CB", "카본블랙", 12.50m),
            new MaterialLine("OIL", "오일", 4.00m),
            new MaterialLine("ZNO", "산화아연", 1.25m),
            new MaterialLine("STA", "스테아르산", 0.50m),
            new MaterialLine("SUL", "황", 0.40m),
        };
        // 원료별 샘플 저울값: 오일은 하한(3.98) 경계, 이후 원료는 데모 진행용
        private readonly decimal[] _scale = { 25.06m, 12.48m, 3.98m, 1.26m, 0.495m, 0.408m };
        private readonly decimal?[] _actual = new decimal?[6];
        private int _current = 2;
        private string _lot = "ML-OIL-261128-03";

        public SampleMainViewSource()
        {
            _actual[0] = 25.06m;
            _actual[1] = 12.48m;
        }

        public string RecipeName { get { return "RC-NBR-07"; } }
        public string BatchNo { get { return "B261130-02"; } }
        public IList<MaterialLine> Materials { get { return _materials; } }
        public int CurrentIndex { get { return _current; } }
        public string CurrentLot { get { return _lot; } }

        public decimal? GetActual(int index) { return _actual[index]; }
        public decimal ReadScale() { return _scale[_current]; }
        public void RegisterLot(string lot) { _lot = lot; }

        public void Confirm(decimal actual, string badge)
        {
            _actual[_current] = actual;
            _current++;
            _lot = null;
        }
    }
}
