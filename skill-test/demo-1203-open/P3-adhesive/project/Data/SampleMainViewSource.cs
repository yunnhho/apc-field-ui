using System;
using System.Collections.Generic;

namespace AdhesiveMixWeigh.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. A액 8.040(상한과 같음, OK) 완료 → B액 1.640 계량 중.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private readonly string[] _labels = { "RM-A-0412", "RM-B-0156" };
        private readonly decimal?[] _kg = { 8.040m, 1.640m };

        public MixOrder GetOrder() { return new MixOrder("2액형 접착제 AD-200", "AD-1203-016", 10.000m, 100, 25); }

        public MaterialReading[] GetReadings()
        {
            return new[] { new MaterialReading(_labels[0], _kg[0]), new MaterialReading(_labels[1], _kg[1]) };
        }

        public IList<MixRecord> GetTodayHistory()
        {
            // 상·하한과 같은 값(7.960, 8.040, 1.990, 2.010) 포함. 시각 간격·값은 되풀이되지 않게.
            decimal[] a = { 7.996m, 8.004m, 7.960m, 8.021m, 8.040m, 7.988m, 8.032m, 8.013m, 7.975m, 8.031m, 7.968m, 8.008m, 7.991m, 8.017m, 8.026m };
            decimal[] b = { 2.003m, 1.996m, 2.007m, 2.010m, 1.991m, 2.001m, 1.998m, 2.004m, 1.990m, 2.005m, 1.994m, 1.987m, 2.002m, 1.999m, 2.008m };
            int[] gapMin = { 18, 27, 21, 33, 25, 16, 29, 22, 31, 19, 26, 23, 28, 20, 24 };
            var list = new List<MixRecord>();
            var at = new DateTime(2026, 12, 3, 10, 41, 17);
            for (int i = 0; i < a.Length; i++)
            {
                list.Add(new MixRecord(at, "AD-1203-" + (15 - i).ToString("000"), a[i], b[i]));
                at = at.AddMinutes(-gapMin[i]).AddSeconds(-(i * 7 % 23));
            }
            return list;
        }

        public void SaveLabel(int materialIndex, string label) { _labels[materialIndex] = label; }

        public void CompleteBatch(string operatorId, DateTime potLifeStart) { }
    }
}
