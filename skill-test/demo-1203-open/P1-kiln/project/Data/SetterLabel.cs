namespace KilnCarLoader.Data
{
    /// <summary>세터 라벨 ST-&lt;제품코드&gt;-nnnn 해석. 대차 KC-nn, 사원증 EMP-nnnnn 형식 검사도 함께.</summary>
    internal static class SetterLabel
    {
        public static bool TryGetProductCode(string label, out string productCode)
        {
            productCode = null;
            if (label == null || !label.StartsWith("ST-")) return false;
            int last = label.LastIndexOf('-');
            if (last <= 3 || !IsDigits(label.Substring(last + 1), 4)) return false;
            productCode = label.Substring(3, last - 3);
            return true;
        }

        public static bool IsCartLabel(string code) { return code != null && code.StartsWith("KC-") && IsDigits(code.Substring(3), 2); }

        public static bool IsBadge(string code) { return code != null && code.StartsWith("EMP-") && IsDigits(code.Substring(4), 5); }

        private static bool IsDigits(string s, int length)
        {
            if (s.Length != length) return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }
    }
}
