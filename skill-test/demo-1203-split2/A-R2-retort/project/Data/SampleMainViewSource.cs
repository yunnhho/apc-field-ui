using System;
using System.Collections.Generic;
using System.Linq;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 기준 시각 2026-11-30 15:10:00.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int RampMinutes = 25, CoolMinutes = 25;   // 샘플 곡선용 승온·냉각 시간

        private static readonly SterCondition[] Conditions =
        {
            new SterCondition("S121-30", 121.1, 30, 8.0, 6.0),
            new SterCondition("S121-40", 121.1, 40, 10.0, 8.0),
            new SterCondition("S118-50", 118.0, 50, 6.0, 5.0),
        };
        private static readonly string[] ProductNames = { "즉석 카레 순한맛 200g", "즉석 카레 진한맛 300g", "즉석 야채죽 250g" };
        private static readonly int[] CartQty = { 1440, 1200, 1320 };
        private static readonly string[] QaBadges = { "EMP-31007", "EMP-31022" };

        private readonly DateTime _now = new DateTime(2026, 11, 30, 15, 10, 0);
        private readonly List<SterilizerState> _states = new List<SterilizerState>();
        private readonly List<BatchRecord> _records = new List<BatchRecord>();
        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();
        private readonly HashSet<string> _usedCarts = new HashSet<string> { "CT-0301" };

        public SampleMainViewSource()
        {
            _states.Add(new SterilizerState(1, SterStage.Hold, "RB1261130-02", ProductNames[0], "S121-30", 3, 121.3, 120.9, 2.05, 4.6, 0, 700, false));
            _states.Add(new SterilizerState(2, SterStage.Done, "RB2261130-01", ProductNames[0], "S121-30", 3, 38.4, 38.9, 1.02, 7.2, 22, 0, false));
            _states.Add(new SterilizerState(3, SterStage.Cool, "RB3261130-01", ProductNames[2], "S118-50", 2, 96.2, 101.8, 0.82, 6.4, 0, 0, false));
            _states.Add(new SterilizerState(4, SterStage.Idle, "", "", "", 0, double.NaN, double.NaN, double.NaN, double.NaN, 0, 0, false));

            _carts["CT-0312"] = new CartInfo("CT-0312", "2611302-07", "FC-CRY-200", ProductNames[0], new DateTime(2026, 11, 30, 14, 2, 10), 1440, "S121-30");
            _carts["CT-0315"] = new CartInfo("CT-0315", "2611302-08", "FC-CRY-200", ProductNames[0], new DateTime(2026, 11, 30, 14, 15, 40), 1440, "S121-30");
            _carts["CT-0309"] = new CartInfo("CT-0309", "2611301-11", "FC-CRY-200", ProductNames[0], new DateTime(2026, 11, 30, 13, 21, 5), 1440, "S121-30");
            _carts["CT-0318"] = new CartInfo("CT-0318", "2611303-02", "FC-POR-250", ProductNames[2], new DateTime(2026, 11, 30, 14, 30, 0), 1320, "S118-50");
            _carts["CT-0301"] = new CartInfo("CT-0301", "2611301-03", "FC-CRY-200", ProductNames[0], new DateTime(2026, 11, 30, 9, 40, 0), 1440, "S121-30");

            BuildRecords();
        }

        public DateTime Now { get { return _now; } }
        public IList<SterilizerState> GetSterilizers() { return _states.ToList(); }
        public SterCondition GetCondition(string sterCode) { return Conditions.First(c => c.Code == sterCode); }
        public IList<string> GetProductNames() { return ProductNames; }

        // ---- 추이 ----
        public double[] GetTemperatureTrend(string batchNo)
        {
            double hold; int holdMin, upTo; double f0;
            return Profile(batchNo, out hold, out holdMin, out upTo, out f0) ? TempCurve(hold, holdMin, upTo) : new double[0];
        }

        public double[] GetF0Trend(string batchNo)
        {
            double hold; int holdMin, upTo; double f0;
            if (!Profile(batchNo, out hold, out holdMin, out upTo, out f0)) return new double[0];
            double[] t = TempCurve(hold, holdMin, upTo);
            var acc = new double[t.Length];
            double sum = 0;
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] >= 100) sum += Math.Pow(10, (t[i] - 121.1) / 10);   // F0 = Σ 10^((T-121.1)/10) · Δt/60, 샘플 간격 1분
                acc[i] = sum;
            }
            // 샘플 곡선은 실측이 아니므로 마지막 점을 현재(최종) F0에 맞춰 비례 보정
            double k = sum > 0 ? f0 / sum : 0;
            for (int i = 0; i < acc.Length; i++) acc[i] *= k;
            return acc;
        }

        private bool Profile(string batchNo, out double hold, out int holdMin, out int upTo, out double f0)
        {
            hold = 0; holdMin = 0; upTo = 0; f0 = 0;
            SterilizerState s = _states.FirstOrDefault(x => x.BatchNo == batchNo && x.Stage != SterStage.Idle);
            if (s != null && s.Stage != SterStage.Done)
            {
                SterCondition c = GetCondition(s.SterCode);
                hold = c.TempC; holdMin = c.HoldMinutes; f0 = s.F0;
                upTo = s.Stage == SterStage.Hold ? RampMinutes + (c.HoldMinutes * 60 - s.HoldRemainSec) / 60
                     : RampMinutes + c.HoldMinutes + 12;   // 냉각 중 12분째
                return true;
            }
            BatchRecord r = GetBatch(batchNo);
            if (r == null) return false;
            SterCondition rc = GetCondition(r.SterCode);
            hold = rc.TempC; holdMin = rc.HoldMinutes; f0 = r.F0; upTo = RampMinutes + rc.HoldMinutes + CoolMinutes;
            return true;
        }

        private static double[] TempCurve(double hold, int holdMin, int upTo)
        {
            var v = new double[upTo + 1];
            for (int t = 0; t <= upTo; t++)
            {
                if (t < RampMinutes) v[t] = 30 + (hold - 30) * t / RampMinutes;
                else if (t <= RampMinutes + holdMin) v[t] = hold - 0.2 + 0.3 * Math.Sin(t * 1.3);
                else v[t] = hold - (hold - 35) * (t - RampMinutes - holdMin) / CoolMinutes;
            }
            return v;
        }

        // ---- 이벤트 ----
        public IList<BatchEvent> GetRecentEvents()
        {
            var list = new List<BatchEvent>
            {
                new BatchEvent(StatusKind.Alarm, At(14, 58, 44), null, 3, "RB3261130-01", "냉각 압력 미달", "최저 0.82 kgf/cm²"),
                new BatchEvent(StatusKind.Warn, At(14, 18, 0), At(14, 18, 8), 2, "RB2261130-01", "온도 편차", "최저 120.9 ℃ · 누적 22초"),
                new BatchEvent(StatusKind.Warn, At(14, 9, 0), At(14, 9, 14), 2, "RB2261130-01", "온도 편차", "최저 120.6 ℃ · 누적 14초"),
            };
            int[] units = { 3, 1, 4, 2, 1, 3, 4 };
            int[] gaps = { 47, 83, 36, 112, 58, 95, 71 };
            DateTime at = At(13, 52, 18);
            for (int i = 0; i < 13; i++)
            {
                int u = units[i % units.Length];
                string batch = "RB" + u + "2611" + (30 - i / 7).ToString("00") + "-0" + (1 + i % 3);
                DateTime start = at.AddSeconds(-(i * 37 % 29));
                if (i % 4 == 1) list.Add(new BatchEvent(StatusKind.Alarm, start, start.AddSeconds(95 + i * 11 % 70), u, batch, "냉각 압력 미달", "최저 " + Rules.Pressure(0.71 + (i * 3 % 25) / 100.0) + " kgf/cm²"));
                else if (i % 4 == 3) list.Add(new BatchEvent(StatusKind.Alarm, start, start.AddSeconds(240 + i * 13 % 90), u, batch, "이상 정지", "M100 발생"));
                else list.Add(new BatchEvent(StatusKind.Warn, start, start.AddSeconds(9 + i * 7 % 31), u, batch, "온도 편차", "최저 " + Rules.Temp(120.1 + (i * 3 % 9) / 10.0) + " ℃ · 누적 " + (9 + i * 7 % 31) + "초"));
                at = at.AddMinutes(-gaps[i % gaps.Length] / 3);
            }
            return list;
        }

        public IList<BatchEvent> GetBatchEvents(string batchNo)
        {
            var list = new List<BatchEvent>();
            BatchRecord r = GetBatch(batchNo);
            if (r == null) return list;
            DateTime hold = r.Start.AddMinutes(RampMinutes + 6);
            if (r.DeviationSec > 0)
            {
                int first = r.DeviationSec * 2 / 3, second = r.DeviationSec - first;
                list.Add(new BatchEvent(StatusKind.Warn, hold, hold.AddSeconds(first), r.Unit, r.BatchNo, "온도 편차", "최저 120.6 ℃ · 누적 " + first + "초"));
                if (second > 0) list.Add(new BatchEvent(StatusKind.Warn, hold.AddMinutes(9), hold.AddMinutes(9).AddSeconds(second), r.Unit, r.BatchNo, "온도 편차", "최저 120.9 ℃ · 누적 " + r.DeviationSec + "초"));
            }
            if (r.Stopped) list.Add(new BatchEvent(StatusKind.Alarm, r.End.AddMinutes(-18), r.End.AddMinutes(-14), r.Unit, r.BatchNo, "이상 정지", "M100 발생"));
            return list;
        }

        private static DateTime At(int h, int m, int s) { return new DateTime(2026, 11, 30, h, m, s); }

        // ---- 카트·배치 ----
        public CartInfo FindCart(string cartCode)
        {
            CartInfo c;
            return _carts.TryGetValue(cartCode, out c) ? c : null;
        }

        public bool IsCartUsed(string cartCode) { return _usedCarts.Contains(cartCode); }

        public string StartBatch(int unit, IList<CartInfo> carts)
        {
            string prefix = "RB" + unit + "261130-";
            int seq = _records.Count(r => r.BatchNo.StartsWith(prefix)) + _states.Count(s => s.Unit == unit && s.BatchNo.StartsWith(prefix)) + 1;
            string batchNo = prefix + seq.ToString("00");
            CartInfo first = carts[0];
            for (int i = 0; i < _states.Count; i++)
                if (_states[i].Unit == unit)
                    _states[i] = new SterilizerState(unit, SterStage.Heat, batchNo, first.ProductName, first.SterCode, carts.Count, 41.0, 39.5, 1.10, 0.0, 0, 0, false);
            foreach (CartInfo c in carts) _usedCarts.Add(c.Cart);
            return batchNo;
        }

        public BatchRecord GetBatch(string batchNo) { return _records.FirstOrDefault(r => r.BatchNo == batchNo); }

        public IList<BatchRecord> SearchBatches(DateTime fromDate, DateTime toDate, int unit, string productName, string judgement)
        {
            DateTime from = fromDate.Date, to = toDate.Date.AddDays(1);
            return _records.Where(r => r.Start >= from && r.Start < to
                    && (unit == 0 || r.Unit == unit)
                    && (productName == null || r.ProductName == productName)
                    && (judgement == null || r.Judgement == judgement))
                .OrderByDescending(r => r.Start).ToList();
        }

        public bool IsQaBadge(string badge) { return QaBadges.Contains(badge); }

        public void SubmitJudgement(string batchNo, string judgement, string remark, string qaBadge)
        {
            for (int i = 0; i < _records.Count; i++)
            {
                BatchRecord r = _records[i];
                if (r.BatchNo != batchNo) continue;
                _records[i] = new BatchRecord(r.BatchNo, r.Unit, r.ProductName, r.SterCode, r.Carts, r.Lots, r.Qty, r.Start, r.End, r.F0, r.DeviationSec, r.Stopped,
                    judgement, qaBadge, _now, remark);
            }
        }

        // ---- 샘플 기록 생성: 11-17 ~ 11-30, 하루 4건(호기 돌려가며) ----
        private void BuildRecords()
        {
            double[] f0Offsets = { 0.6, 1.1, 0.3, 0.9, -1.0, 0.4, 1.4, -2.6, 0.7, 0.2, -0.6, 1.8 };
            int[] devs = { 0, 0, 12, 0, 0, 31, 0, 0, 0, 74, 0, 18 };
            int[] startMin = { 6 * 60 + 40, 9 * 60 + 10, 12 * 60 + 55, 15 * 60 + 20 };
            int seqIndex = 0;
            for (int day = 17; day <= 30; day++)
            {
                int slots = day == 30 ? 1 : 4;
                for (int s = 0; s < slots; s++, seqIndex++)
                {
                    int unit = day == 30 ? (s == 0 ? 1 : 4) : (day + s) % 4 + 1;
                    int cond = (seqIndex * 5 + seqIndex / 3) % 3;
                    SterCondition c = Conditions[cond];
                    DateTime start = new DateTime(2026, 11, day).AddMinutes(startMin[s] + seqIndex * 7 % 25);
                    double f0 = Math.Round(c.TargetF0 + f0Offsets[seqIndex % f0Offsets.Length], 1);
                    if (seqIndex == 40) f0 = c.MinF0;       // 경계: F0 = 최소 F0 → 주의
                    if (seqIndex == 44) f0 = c.TargetF0;   // 경계: F0 = 목표 F0 → 정상
                    AddRecord(unit, day, cond, start, f0, devs[seqIndex % devs.Length], seqIndex);
                }
            }
            // 2호기 완료·QA 판정 대기(메인 화면의 2호기와 같은 배치)
            _records.Add(new BatchRecord("RB2261130-01", 2, ProductNames[0], "S121-30", new[] { "CT-0305", "CT-0306", "CT-0308" },
                new[] { "2611301-05", "2611301-06", "2611301-09" }, 3 * CartQty[0], At(13, 38, 0), At(14, 58, 0), 7.2, 22, false, "미판정", "", null, ""));
        }

        private void AddRecord(int unit, int day, int cond, DateTime start, double f0, int dev, int idx)
        {
            SterCondition c = Conditions[cond];
            string prefix = "RB" + unit + "2611" + day.ToString("00") + "-";
            int seq = _records.Count(r => r.BatchNo.StartsWith(prefix)) + 1;
            int carts = 2 + idx % 3;
            var cartCodes = new string[carts];
            var lots = new string[carts];
            for (int i = 0; i < carts; i++)
            {
                cartCodes[i] = "CT-" + (100 + idx * 4 + i).ToString("0000");
                lots[i] = "2611" + day.ToString("00") + (1 + (idx + i) % 3) + "-" + (1 + (idx * 3 + i * 5) % 14).ToString("00");
            }
            DateTime end = start.AddMinutes(RampMinutes + c.HoldMinutes + CoolMinutes);
            bool stopped = idx == 11;
            var probe = new BatchRecord("", unit, "", c.Code, cartCodes, lots, 0, start, end, f0, dev, stopped, "", "", null, "");
            string word;
            Rules.BatchStatus(probe, c, out word);
            string judgement = "미판정", qa = "", remark = "";
            DateTime? at = null;
            bool recent = day == 30;
            if (!recent)
            {
                at = end.AddMinutes(25 + idx * 17 % 110);
                qa = QaBadges[idx % 2];
                if (word == Rules.Hold) judgement = idx % 2 == 0 ? "보류" : "폐기";
                else if (word == Rules.Caution && idx % 2 == 0) { judgement = "출고 가능"; remark = "최소 F0 이상 · 프로브 재확인 후 출고"; }
                else if (word == Rules.Caution) judgement = "보류";
                else judgement = "출고 가능";
            }
            _records.Add(new BatchRecord(prefix + seq.ToString("00"), unit, ProductNames[cond], c.Code, cartCodes, lots, carts * CartQty[cond],
                start, end, f0, dev, stopped, judgement, qa, at, remark));
        }
    }
}
