using System.Linq;
using System.Text.RegularExpressions;

namespace KilnCarLoader.Data
{
    /// <summary>화면 확인·render용 샘플 데이터: 대차 K-07, 4/6 적재 상태.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        public const int SlotCount = 6;
        private static readonly Regex SetterLabel = new Regex(@"^ST-([A-Z0-9]+)-(\d{4})$");
        private readonly string[] _loaded = { "ST-A96-0412", "ST-A96-0413", "ST-A96-0415", "ST-A96-0418", null, null };

        public string CarNo { get { return "K-07"; } }
        public string ProductCode { get { return "A96"; } }
        public string ProductName { get { return "알루미나 기판"; } }
        public string FiringProgram { get { return "P-12 (승온 6단)"; } }
        public int TargetTempC { get { return 1250; } }
        public string[] LoadedLabels { get { return (string[])_loaded.Clone(); } }

        public string TryLoad(string setterLabel)
        {
            int next = System.Array.IndexOf(_loaded, null);
            if (next < 0) return "6자리가 모두 찼습니다";
            var m = SetterLabel.Match(setterLabel);
            if (!m.Success) return "세터 라벨이 아닙니다 · " + setterLabel;
            if (m.Groups[1].Value != ProductCode) return "소성 지시와 다른 제품 · " + m.Groups[1].Value + " ≠ " + ProductCode;
            if (_loaded.Contains(setterLabel)) return "이미 올린 세터 · " + setterLabel;
            _loaded[next] = setterLabel;
            return null;
        }

        public void Dispatch(string carLabel, string badge)
        {
            // TODO: 실제 구현은 투입 기록(대차·작업자·시각)을 PLC/DB에 넘긴다.
        }
    }
}
