namespace KilnCarLoader.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 대차 K-07, 4/6 적재, 소성 지시 AL23A.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private string[] _labels = { "ST-AL23A-0412", "ST-AL23A-0413", "ST-AL23A-0409", "ST-AL23A-0420", null, null };
        private int _cartIndex = 7;

        public string GetCartNo() { return "K-" + _cartIndex.ToString("00"); }

        public string GetCartLabel() { return "KC-" + _cartIndex.ToString("00"); }

        public string[] GetLoadedLabels() { return (string[])_labels.Clone(); }

        public FiringOrder GetOrder() { return new FiringOrder("AL23A", "알루미나 기판", "P-07 알루미나 본소성", 1250); }

        public void Load(string setterLabel)
        {
            for (int i = 0; i < _labels.Length; i++)
            {
                if (_labels[i] != null) continue;
                _labels[i] = setterLabel;
                return;
            }
        }

        public void Dispatch(string cartLabel, string badge)
        {
            _cartIndex++;
            _labels = new string[6];
        }
    }
}
