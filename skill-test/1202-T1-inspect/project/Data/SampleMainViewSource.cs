using System;
using System.Collections.Generic;

namespace DiscFinalCheck.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 오늘 200건 · NG 4건(불량률 2.0 %, 경고 경계값).
    /// 샘플 측정: 시리얼 끝자리 7 = 런아웃 NG, 끝자리 3 = 외경 상한 경계값(OK), 그 밖은 OK.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string ScrappedSample = "BD-261202-0177";
        private readonly List<DiscMeasurement> _history = new List<DiscMeasurement>();
        private readonly HashSet<string> _scrapped = new HashSet<string> { ScrappedSample };
        private int _total = 200, _ng = 4;
        private DiscMeasurement _pending;

        public SampleMainViewSource()
        {
            var at = new DateTime(2026, 12, 2, 10, 15, 0);
            for (int i = 0; i < 18; i++, at = at.AddSeconds(-(37 + i * i * 3 % 29 + i % 4 * 11)))
                _history.Add(Sample(i, at));
            _pending = _history[0];   // 맨 위 NG는 아직 처리 등록 전
        }

        public IList<DiscMeasurement> GetTodayHistory() { return _history; }
        public int GetTodayInspected() { return _total; }
        public int GetTodayNg() { return _ng; }
        public DiscMeasurement GetPendingNg() { return _pending; }
        public bool IsScrapped(string serial) { return _scrapped.Contains(serial); }

        public DiscMeasurement Measure(string serial)
        {
            char last = serial[serial.Length - 1];
            var m = new DiscMeasurement(serial, DateTime.Now,
                last == '3' ? 280.10m : 279.96m + last % 5 / 100m,
                22.00m + (last % 4 - 1) / 100m,
                last == '7' ? 0.034m : 0.012m + last % 6 / 1000m,
                0.004m + last % 4 / 1000m);
            _history.Insert(0, m);
            _total++;
            if (DiscSpec.Faults(m).Count > 0) { _ng++; _pending = m; }
            return m;
        }

        public void RegisterDisposition(string serial, string disposition, string chiefBadge)
        {
            if (disposition == "폐기") _scrapped.Add(serial);
            _pending = null;
        }

        // 최신 i번째 샘플. 값·간격이 되풀이로 보이지 않게 주기를 서로 다르게 둔다. 경계값 행(외경 280.10 등)을 섞는다.
        private static DiscMeasurement Sample(int i, DateTime at)
        {
            string serial = "BD-261202-" + (187 - i - i / 5).ToString("0000");
            decimal outer = 280.00m + (i * 7 % 15 - 7) / 100m;
            decimal thickness = 22.00m + (i * 5 % 9 - 4) / 100m;
            decimal runout = (8 + i * 7 % 19) / 1000m;
            decimal parallelism = (2 + i * 3 % 7) / 1000m;
            if (i % 11 == 5) outer = 280.10m;
            if (i % 13 == 4) thickness = 22.05m;
            if (i % 10 == 3) runout = 0.030m;
            if (i % 12 == 6) parallelism = 0.010m;
            if (i == 0) runout = 0.034m;
            if (i == 9) outer = 280.13m;
            if (i == 17) parallelism = 0.012m;
            if (i == 12) thickness = 21.93m;
            return new DiscMeasurement(serial, at, outer, thickness, runout, parallelism);
        }
    }
}
