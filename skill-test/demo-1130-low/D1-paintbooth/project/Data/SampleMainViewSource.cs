using System;
using System.Collections.Generic;

namespace BumperPaintBoothMonitor.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 현재 14:32:10, H-0527 투입 중(14:32:00 투입).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int CurrentHanger = 527, TrendPoints = 97, TrendStepMinutes = 5;
        private const string SampleConfirmer = "박반장";
        private static readonly DateTime Today = new DateTime(2026, 11, 30);
        private static readonly DateTime LastHangerAt = Today.AddHours(14).AddMinutes(32);

        private readonly List<Deviation> _deviations = new List<Deviation>();

        public SampleMainViewSource()
        {
            // 최근 것이 먼저. 영향 행거는 투입 시각(90초 간격)으로 계산한다.
            Add(PaintSpec.Clear, PaintSpec.Humi, At(14, 21, 40), null, 76, "", "", "");
            Add(PaintSpec.Base, PaintSpec.DiffP, At(13, 5, 10), At(13, 9, 40), 4, "추가 검사", "박반장", "차압 센서 점검 후 복귀");
            Add(PaintSpec.Pretreat, PaintSpec.Temp, At(12, 20, 0), At(12, 21, 55), 25.3, "영향 없음", "김품질", "");
            Add(PaintSpec.Base, PaintSpec.Temp, At(11, 48, 20), At(11, 52, 5), 25.6, "추가 검사", "박반장", "육안 검사 이상 없음");
            Add(PaintSpec.Primer, PaintSpec.Wind, At(9, 12, 40), At(9, 15, 10), 0.27, "영향 없음", "김품질", "필터 교체 전 일시 저하");
            Add(PaintSpec.Clear, PaintSpec.Humi, At(8, 41, 0), At(8, 55, 20), 78, "재도장", "박반장", "백화 발생 3대 재도장");
            Add(PaintSpec.Oven, PaintSpec.Temp, At(7, 58, 30), At(8, 6, 15), 129.4, "추가 검사", "김품질", "경화도 측정 합격");
            Add(PaintSpec.Primer, PaintSpec.Temp, At(7, 31, 5), At(7, 32, 40), 25.2, "영향 없음", "박반장", "");
            Add(PaintSpec.Clear, PaintSpec.DiffP, At(6, 44, 50), At(6, 49, 5), 3, "추가 검사", "김품질", "먼지 부착 샘플 확인");
            Add(PaintSpec.Base, PaintSpec.Humi, At(5, 52, 10), At(5, 58, 40), 77, "재도장", "박반장", "클리어 투입 전 재도장 2대");
            Add(PaintSpec.Pretreat, PaintSpec.Wind, At(5, 20, 30), At(5, 22, 5), 0.28, "영향 없음", "김품질", "");
            Add(PaintSpec.Clear, PaintSpec.Temp, At(4, 47, 0), At(4, 53, 25), 25.4, "추가 검사", "박반장", "광택 측정 합격");
            Add(PaintSpec.Primer, PaintSpec.DiffP, At(4, 15, 10), At(4, 19, 50), 17, "추가 검사", "김품질", "");
            Add(PaintSpec.Base, PaintSpec.Wind, At(3, 38, 0), At(3, 39, 30), 0.52, "영향 없음", "박반장", "");
            Add(PaintSpec.Oven, PaintSpec.Temp, At(3, 2, 45), At(3, 10, 0), 146.8, "재도장", "김품질", "과경화 의심 5대");
            Add(PaintSpec.Clear, PaintSpec.Wind, At(2, 41, 20), At(2, 44, 10), 0.28, "추가 검사", "박반장", "먼지 부착 샘플 확인");
            Add(PaintSpec.Pretreat, PaintSpec.DiffP, At(2, 10, 5), At(2, 11, 40), 4, "영향 없음", "김품질", "");
            Add(PaintSpec.Primer, PaintSpec.Humi, At(1, 47, 30), At(1, 52, 15), 54, "추가 검사", "박반장", "");
            Add(PaintSpec.Clear, PaintSpec.DiffP, At(1, 30, 10), At(1, 33, 0), 16, "영향 없음", "박반장", "");
        }

        public DateTime Now { get { return Today.AddHours(14).AddMinutes(32).AddSeconds(10); } }

        public IList<BoothReading> GetBooths()
        {
            return new List<BoothReading>
            {
                new BoothReading("전처리", false, new double?[] { 22.8, 62, 0.41, 15 }),      // 차압 15 = 상한(주의)
                new BoothReading("프라이머", false, new double?[] { 22.4, 68, 0.36, 7 }),
                new BoothReading("베이스", false, new double?[] { 23.0, 65, 0.40, 10 }),
                new BoothReading("클리어", false, new double?[] { 23.4, 76, 0.38, 12 }),      // 습도 상한 초과(이탈 중)
                new BoothReading("오븐", true, new double?[] { 112.4, null, null, null }),     // 정지, 냉각 중
            };
        }

        public double[] GetTrend(int booth, int item)
        {
            Range r = PaintSpec.GetRange(booth, item);
            if (r == null) return new double[0];
            double current = GetBooths()[booth].Values[item].Value;
            double mid = (r.Lo + r.Hi) / 2, swing = (r.Hi - r.Lo) * 0.12;
            var v = new double[TrendPoints];
            for (int i = 0; i < TrendPoints; i++) v[i] = mid + swing * Math.Sin(i / 8.0 + booth + item * 2);
            int ramp = booth == PaintSpec.Oven ? 12 : (booth == PaintSpec.Clear && item == PaintSpec.Humi ? 10 : 4);
            double from = v[TrendPoints - 1 - ramp];
            for (int k = 1; k <= ramp; k++) v[TrendPoints - 1 - ramp + k] = from + (current - from) * k / ramp;
            if (booth == PaintSpec.Clear && item == PaintSpec.Humi)
            {
                v[TrendPoints - 4] = 72.0; v[TrendPoints - 3] = 75.4; v[TrendPoints - 2] = 75.8; v[TrendPoints - 1] = current;
            }
            return v;
        }

        public LineInput GetLineInput() { return new LineInput("H-" + CurrentHanger.ToString("0000"), "PB-1130-07", "NH-883P"); }

        public IList<Deviation> GetDeviations() { return _deviations.ToArray(); }

        public string RegisterAction(int deviationId, string action, string remark)
        {
            int i = _deviations.FindIndex(d => d.Id == deviationId);
            if (i >= 0) _deviations[i] = _deviations[i].WithAction(action, SampleConfirmer, remark);
            return SampleConfirmer;
        }

        private static DateTime At(int h, int m, int s) { return Today.AddHours(h).AddMinutes(m).AddSeconds(s); }

        private void Add(int booth, int item, DateTime start, DateTime? end, double worst, string action, string confirmer, string remark)
        {
            int first, last;
            HangersBetween(start, end ?? LastHangerAt, out first, out last);
            _deviations.Add(new Deviation(_deviations.Count + 1, booth, item, start, end, worst, first, last, action, confirmer, remark));
        }

        // 행거 N은 LastHangerAt - 90초 × (CurrentHanger - N) 에 투입된다. 구간 안에 투입된 행거 범위(없으면 0, 0).
        private static void HangersBetween(DateTime start, DateTime end, out int first, out int last)
        {
            int kMax = (int)Math.Floor((LastHangerAt - start).TotalSeconds / PaintSpec.HangerIntervalSeconds);
            int kMin = (int)Math.Ceiling((LastHangerAt - end).TotalSeconds / PaintSpec.HangerIntervalSeconds);
            if (kMin < 0) kMin = 0;
            if (kMin > kMax) { first = 0; last = 0; return; }
            first = CurrentHanger - kMax; last = CurrentHanger - kMin;
        }
    }
}
