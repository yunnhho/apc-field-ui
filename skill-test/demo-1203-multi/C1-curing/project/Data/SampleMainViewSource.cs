using System;
using System.Collections.Generic;
using System.Globalization;

namespace TireCureOps.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 값은 서로 맞춘다(집계 = 가류기 표, 계획 현재 규격 = 금형 규격).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string A = "2055516", B = "2155517", C = "2255017";
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 3, 10, 30, 0);

        private readonly PressInfo[] _presses;
        private readonly List<PlanItem> _plan = new List<PlanItem>();
        private readonly List<LoadRecord> _history = new List<LoadRecord>();

        public SampleMainViewSource()
        {
            _presses = new[]
            {
                Run(1, 312, 170, 15.0, A), Idle(2, 168, A), Run(3, 540, 171, 15.2, A), Change(4, 96, C),
                Run(5, 128, 169, 14.9, B), Run(6, 455, 174, 15.1, C),   // 온도 상한 173 초과 → 이상
                Run(7, 640, 170, 15.0, A), Idle(8, 166, B),
                Run(9, 85, 173, 15.5, B),                               // 온도·압력 상한과 같음 → 정상
                Run(10, 700, 172, 15.3, C),
                Run(11, 735, 170, 15.0, A),                             // 설정 시간 12:00 초과 → 이상
                Run(12, 205, 168, 14.5, A),                             // 압력 하한과 같음 → 정상
                Idle(13, 164, C),
                Run(14, 720, 171, 14.8, B),                             // 설정 시간과 같음 → 정상
                Change(15, 102, A), Run(16, 390, 167, 15.0, C),         // 온도 하한과 같음 → 정상
            };

            Plan(4, C, A, 9, 30, 85, true); Plan(15, A, B, 10, 0, 120, true);
            Plan(3, A, C, 11, 30, 180, false); Plan(14, B, A, 12, 30, 35, false);
            Plan(9, B, C, 13, 30, 200, false);                          // 200타 = 경고 시작(포함)
            Plan(2, A, C, 14, 30, 410, false); Plan(7, A, B, 15, 30, 640, false);
            Plan(8, B, A, 17, 0, 760, false); Plan(12, A, B, 19, 0, 1950, false);
            Plan(10, C, A, 21, 0, 2180, false); Plan(13, C, B, 22, 30, 2330, false);
            Plan(1, A, C, 16, 0, 1180, false); Plan(5, B, A, 18, 0, 1540, false);
            _plan.Add(new PlanItem(6, C, A, new DateTime(2026, 12, 4, 1, 30, 0), 90, 1420, false));
            _plan.Add(new PlanItem(16, C, B, new DateTime(2026, 12, 4, 3, 30, 0), 90, 2300, false));
            _plan.Add(new PlanItem(11, A, B, new DateTime(2026, 12, 4, 5, 30, 0), 90, 2750, false));
            _plan.Sort((x, y) => x.Start.CompareTo(y.Start));

            // 투입 이력(최근이 앞). 생산 시각 = 바코드 날짜 + 일련번호 분(샘플 규칙)이라 숙성 시간이 서로 다르다.
            Seed(10, 28, 35, 9, "R", B, "261203", 388, "");
            Seed(10, 28, 12, 9, "L", B, "261203", 391, "");
            Seed(10, 27, 58, 9, "L", C, "261203", 402, "규격 불일치");
            Seed(10, 27, 52, 5, "R", B, "261203", 233, "");
            Seed(10, 27, 30, 5, "L", B, "261203", 230, "");
            Seed(10, 26, 35, 12, "R", A, "261203", 510, "");                // 숙성 정확히 02:00:00 → OK
            Seed(10, 26, 10, 12, "L", A, "261203", 480, "");
            Seed(10, 25, 55, 12, "L", A, "261203", 540, "숙성 부족");       // 01:30:00
            Seed(10, 24, 48, 1, "R", A, "261203", 233, "");
            Seed(10, 24, 20, 1, "L", A, "261203", 230, "");
            Seed(10, 23, 30, 16, "R", C, "261203", 176, "");
            Seed(10, 23, 2, 16, "L", C, "261203", 171, "");
            Seed(10, 22, 25, 6, "R", C, "261202", 630, "");                 // 숙성 정확히 24:00:00 → OK
            Seed(10, 22, 10, 6, "L", C, "261203", 360, "");
            Seed(10, 21, 55, 6, "L", C, "261202", 625, "숙성 초과");        // 24:05:00
            Seed(10, 6, 30, 7, "R", A, "261203", 201, "");
            Seed(10, 6, 2, 7, "L", A, "261203", 198, "");
            Seed(10, 5, 11, 10, "R", C, "261203", 155, "");
            Seed(10, 4, 40, 10, "L", C, "261203", 152, "");
            Seed(10, 3, 25, 3, "R", A, "261203", 310, "");
            Seed(10, 2, 58, 3, "L", A, "261203", 307, "");
            Seed(10, 2, 10, 14, "R", B, "261203", 289, "");
            Seed(10, 1, 44, 14, "L", B, "261203", 286, "");
            Seed(9, 58, 20, 5, "R", B, "261203", 120, "");
            Seed(9, 58, 0, 5, "L", B, "261203", 118, "");
            Seed(9, 57, 40, 12, "L", B, "261203", 451, "규격 불일치");
        }

        public DateTime Now { get { return SampleNow; } }

        public IList<PressInfo> GetPresses() { return (PressInfo[])_presses.Clone(); }

        public int GetTodayCureCount() { return 187; }

        public double[] GetTrend(int pressNo, bool temperature)
        {
            var p = _presses[pressNo - 1];
            double now = temperature ? p.TempC : p.PressBar;
            if (double.IsNaN(now)) return new double[0];
            double step = temperature ? 1.0 : 0.1;
            // 과거 → 현재. 이상 가류기는 기준을 벗어나는 쪽으로 올라간다. 마지막 점 = 현재값.
            double[] offsets = { -0.6, -0.2, -0.5, 0.1, -0.3, -0.7, -0.2, 0.0, -0.4, -0.1, -0.3, 0.0 };
            var v = new double[offsets.Length];
            for (int i = 0; i < v.Length; i++) v[i] = now + offsets[i] * step * (Math.Abs(pressNo % 3) + 1);
            v[v.Length - 1] = now;
            return v;
        }

        public IList<PlanItem> GetMoldPlan() { return _plan.ToArray(); }

        public string[] GetHoldReasons()
        {
            return new[] { "타이어 재검사", "금형 점검 필요", "온도·압력 센서 점검", "가류기 설비 점검", "기타(반장 판단)" };
        }

        public bool TryGetProducedAt(string tireBarcode, out DateTime producedAt)
        {
            string spec; DateTime date;
            producedAt = DateTime.MinValue;
            if (!CureRules.TryParseTire(tireBarcode, out spec, out date)) return false;
            producedAt = date.AddMinutes(int.Parse(tireBarcode.Substring(tireBarcode.Length - 4), CultureInfo.InvariantCulture) % 1440);
            return true;
        }

        public IList<LoadRecord> GetLoadHistory() { return _history.ToArray(); }

        public void AddLoadRecord(LoadRecord record) { _history.Insert(0, record); }

        public void StartCure(int pressNo, string tireL, string tireR)
        {
            var p = _presses[pressNo - 1];
            _presses[pressNo - 1] = new PressInfo(pressNo, PressState.Running, 0, CureRules.TempRef, CureRules.PressRef,
                p.MoldLSpec, p.MoldRSpec, tireL, tireR);
        }

        public void StartMoldChange(int pressNo, string moldBarcode, string badgeNo)
        {
            var p = _presses[pressNo - 1];
            _presses[pressNo - 1] = new PressInfo(pressNo, PressState.MoldChange, 0, p.TempC, double.NaN, p.MoldLSpec, p.MoldRSpec, "", "");
            int i = _plan.FindIndex(x => x.PressNo == pressNo);
            if (i >= 0)
            {
                var x = _plan[i];
                _plan[i] = new PlanItem(x.PressNo, x.CurrentSpec, x.NextSpec, x.Start, x.DurationMin, x.ShotsLeft, true);
            }
        }

        public void HoldFault(int pressNo, string reason, string chiefBadgeNo)
        {
            var p = _presses[pressNo - 1];
            _presses[pressNo - 1] = new PressInfo(pressNo, PressState.Idle, 0, p.TempC, double.NaN, p.MoldLSpec, p.MoldRSpec, "", "");
        }

        private static string Tire(string spec, string yymmdd, int serial)
        {
            return "GT-" + spec + "-" + yymmdd + "-" + serial.ToString("0000");
        }

        private static PressInfo Run(int no, int elapsed, double temp, double bar, string spec)
        {
            return new PressInfo(no, PressState.Running, elapsed, temp, bar, spec, spec,
                Tire(spec, "261203", 300 + no * 11), Tire(spec, "261203", 301 + no * 11));
        }

        private static PressInfo Idle(int no, double temp, string spec)
        {
            return new PressInfo(no, PressState.Idle, 0, temp, double.NaN, spec, spec, "", "");
        }

        private static PressInfo Change(int no, double temp, string spec)
        {
            return new PressInfo(no, PressState.MoldChange, 0, temp, double.NaN, spec, spec, "", "");
        }

        private void Plan(int no, string cur, string next, int h, int m, int shots, bool inProgress)
        {
            _plan.Add(new PlanItem(no, cur, next, new DateTime(2026, 12, 3, h, m, 0), 90, shots, inProgress));
        }

        private void Seed(int h, int m, int s, int press, string side, string spec, string yymmdd, int serial, string ngKind)
        {
            _history.Add(new LoadRecord(new DateTime(2026, 12, 3, h, m, s), "CP-" + press.ToString("00"), side,
                Tire(spec, yymmdd, serial), spec, ngKind.Length == 0, ngKind));
        }
    }
}
