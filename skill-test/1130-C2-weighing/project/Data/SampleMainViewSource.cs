using System;
using System.Collections.Generic;

namespace RubberWeighing.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 원료 6종 중 2종 확정, 3번째(오일) 계량 중.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int RampSteps = 8;
        private const int RampStart = 2;   // 시작 눈금: 목표보다 3 눈금 아래

        private readonly List<Material> _materials = new List<Material>
        {
            new Material("생고무", "NBR", 25.00m),
            new Material("카본블랙", "CB", 12.50m),
            new Material("오일", "OIL", 4.00m),
            new Material("산화아연", "ZNO", 1.25m),
            new Material("스테아르산", "STA", 0.50m),
            new Material("황", "SUL", 0.40m)
        };
        private readonly List<WeighingResult> _results = new List<WeighingResult>();
        private int _ramp = RampStart;

        public SampleMainViewSource()
        {
            CurrentLot = "ML-OIL-261128-02";
            DateTime day = DateTime.Today;
            _results.Add(new WeighingResult(25.03m, "ML-NBR-261128-01", "EMP-10482", day.AddHours(10).AddMinutes(12).AddSeconds(41)));
            _results.Add(new WeighingResult(12.44m, "ML-CB-261127-03", "EMP-10482", day.AddHours(10).AddMinutes(16).AddSeconds(8)));
        }

        public string CurrentLot { get; private set; }

        public void SetLot(string lot) { CurrentLot = lot; _ramp = RampStart; }

        public string RecipeName { get { return "RC-NBR-07"; } }
        public string BatchNo { get { return "B261130-03"; } }
        public IList<Material> Materials { get { return _materials; } }
        public int CurrentIndex { get { return _results.Count; } }

        public WeighingResult GetResult(int index)
        {
            return index < _results.Count ? _results[index] : null;
        }

        // 샘플 저울: 목표 근처를 눈금 단위로 오르내린다(미달 → 경계 → 초과).
        public decimal ReadScale()
        {
            if (CurrentIndex >= _materials.Count) return 0m;
            decimal target = _materials[CurrentIndex].Target;
            decimal res = WeighingRules.Resolution(target);
            decimal unit = Math.Max(res, Math.Round(target * WeighingRules.Tolerance(target) / 4m / res) * res);
            decimal value = target + (_ramp - RampSteps / 2 - 1) * unit;
            _ramp = (_ramp + 1) % RampSteps;
            return Math.Round(value / res) * res;
        }

        public void Confirm(decimal actual, string lot, string badge)
        {
            _results.Add(new WeighingResult(actual, lot, badge, DateTime.Now));
            CurrentLot = null;
            _ramp = RampStart;
        }
    }
}
