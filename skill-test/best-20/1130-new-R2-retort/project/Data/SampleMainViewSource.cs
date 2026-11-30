using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터. 모든 값(F0, 편차, 이벤트, 판정)은 샘플 곡선(RetortSim)에서 규칙 함수(BatchRules)로 계산하므로
    /// 타일·판정판·카드·조회 표·QA dialog가 서로 맞는다.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 10, 14, 10);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static readonly SterCondition[] Conditions =
        {
            new SterCondition("S121-30", 121.1, 30, 8.0, 6.0),
            new SterCondition("S121-40", 121.1, 40, 10.0, 8.0),
            new SterCondition("S118-50", 118.0, 50, 6.0, 5.0),
        };

        private static readonly string[] ProductNames = { "즉석 카레 순한맛 200g", "즉석 카레 매운맛 300g", "즉석 야채죽 250g" };
        private static readonly int[] PouchesPerCart = { 1440, 1200, 1320 };

        private sealed class Batch
        {
            public string BatchNo;
            public int Retort;
            public SterCondition Cond;
            public DateTime Start;
            public RetortSim Sim;
            public int CartCount;
            public bool Live;     // 지금 살균기를 차지하고 있음(진행 중이거나 QA 판정 대기)
            public QaVerdict Verdict;
            public string QaId;
            public DateTime? QaTime;
            public string[] Lots;

            public string Product { get { return ProductNames[Array.IndexOf(Conditions, Cond)]; } }
            public int Quantity { get { return CartCount * PouchesPerCart[Array.IndexOf(Conditions, Cond)]; } }
            public int ElapsedSec(DateTime now) { return Math.Max(0, (int)(now - Start).TotalSeconds); }
            public bool IsDone(DateTime now) { return ElapsedSec(now) >= Sim.Total; }
        }

        private readonly List<Batch> _batches = new List<Batch>();
        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();

        public SampleMainViewSource()
        {
            BuildBatches();
            BuildCarts();
        }

        public DateTime Now { get { return SampleNow; } }

        public SterCondition GetCondition(string code) { return Conditions.First(c => c.Code == code); }

        public IList<string> GetProducts() { return ProductNames; }

        public RetortStatus[] GetRetorts()
        {
            var list = new RetortStatus[4];
            for (int n = 1; n <= 4; n++)
            {
                Batch b = _batches.FirstOrDefault(x => x.Live && x.Retort == n);
                list[n - 1] = b == null ? new RetortStatus(n, RetortStage.Standby, null, null, null, 0, 0, 0, null, null, null, 0, 0, false) : StatusOf(b);
            }
            return list;
        }

        private RetortStatus StatusOf(Batch b)
        {
            int sec = b.ElapsedSec(SampleNow);
            bool done = b.IsDone(SampleNow);
            int i = done ? b.Sim.Total - 1 : sec;
            RetortStage stage = done ? RetortStage.Done : i < b.Sim.HoldStart ? RetortStage.Heat : i < b.Sim.HoldEnd ? RetortStage.Hold : RetortStage.Cool;
            int hold = Math.Max(0, Math.Min(i, b.Sim.HoldEnd) - b.Sim.HoldStart);
            return new RetortStatus(b.Retort, stage, b.BatchNo, b.Cond.Code, b.Product, b.CartCount, b.Quantity, hold,
                b.Sim.Pv2[i], b.Sim.Pv1[i], b.Sim.Pressure[i], b.Sim.F0Cum[i], b.Sim.DeviationUntil(i), done && b.Sim.StopAt >= 0);
        }

        public bool HasColdProbe(int retort) { return true; }   // 샘플은 전부 장착

        public CartInfo LookupCart(string barcode)
        {
            CartInfo c;
            return _carts.TryGetValue(barcode, out c) ? c : null;
        }

        public string StartBatch(int retort, IList<CartInfo> carts)
        {
            SterCondition cond = GetCondition(carts[0].ConditionCode);
            int seq = _batches.Count(x => x.Retort == retort && x.Start.Date == SampleNow.Date) + 1;
            var b = new Batch
            {
                BatchNo = "RB" + retort + SampleNow.ToString("yyMMdd", Inv) + "-" + seq.ToString("00"), Retort = retort, Cond = cond, Start = SampleNow,
                Sim = RetortSim.Build(cond, cond.TargetF0 + 1.5, 0, false, -1), CartCount = carts.Count, Live = true, Lots = carts.Select(c => c.LotNo).ToArray(),
            };
            _batches.Add(b);
            foreach (CartInfo c in carts) _carts[c.Barcode] = new CartInfo(c.Barcode, c.LotNo, c.ProductName, c.ConditionCode, c.FillEnd, c.Quantity, b.BatchNo);
            return b.BatchNo;
        }

        public BatchRecord GetBatch(string batchNo)
        {
            Batch b = _batches.FirstOrDefault(x => x.BatchNo == batchNo);
            return b == null || !b.IsDone(SampleNow) ? null : RecordOf(b);
        }

        public BatchTrend GetBatchTrend(string batchNo)
        {
            Batch b = _batches.First(x => x.BatchNo == batchNo);
            int last = b.IsDone(SampleNow) ? b.Sim.Total - 1 : b.ElapsedSec(SampleNow);
            var idx = new List<int>();
            for (int t = 0; t < last; t += RetortSim.ChartStepSec) idx.Add(t);
            idx.Add(last);
            return new BatchTrend(idx.Select(t => b.Sim.Pv2[t]).ToArray(), idx.Select(t => b.Sim.F0Cum[t]).ToArray(),
                new[] { "00:00", BatchRules.Mmss(last / 2), BatchRules.Mmss(last) }, b.Cond.Temperature, b.Cond.TargetF0, b.Cond.MinF0);
        }

        public bool IsQaBadge(string badge) { return badge == "EMP-31007" || badge == "EMP-31022"; }

        public void SubmitJudgement(string batchNo, QaVerdict verdict, string remark, string qaId)
        {
            Batch b = _batches.First(x => x.BatchNo == batchNo);
            b.Verdict = verdict; b.QaId = qaId; b.QaTime = SampleNow; b.Live = false;
        }

        public IList<BatchRecord> QueryBatches(BatchQuery q)
        {
            return _batches.Where(b => b.IsDone(SampleNow) && b.Start.Date >= q.From.Date && b.Start.Date <= q.To.Date
                    && (q.Retort == 0 || b.Retort == q.Retort) && (q.Product == null || b.Product == q.Product) && Matches(b.Verdict, q.Verdict))
                .OrderByDescending(b => b.Start).Select(RecordOf).ToList();
        }

        private static bool Matches(QaVerdict v, VerdictFilter f)
        {
            switch (f)
            {
                case VerdictFilter.Undecided: return v == QaVerdict.None;
                case VerdictFilter.Release: return v == QaVerdict.Release;
                case VerdictFilter.Hold: return v == QaVerdict.Hold;
                case VerdictFilter.Discard: return v == QaVerdict.Discard;
                default: return true;
            }
        }

        private BatchRecord RecordOf(Batch b)
        {
            int last = b.Sim.Total - 1;
            bool stop = b.Sim.StopAt >= 0;
            double f0 = b.Sim.F0Cum[last];
            int dev = b.Sim.DeviationUntil(last);
            BatchState state = BatchRules.FinalState(f0, dev, stop, b.Cond);
            return new BatchRecord(b.BatchNo, b.Retort, b.Product, b.Cond.Code, b.CartCount, b.Quantity, b.Start, b.Start.AddSeconds(b.Sim.Total),
                f0, b.Cond.MinF0, b.Cond.TargetF0, dev, state, BatchRules.StateReason(state, f0, dev, stop, b.Cond), b.Verdict, b.QaId, b.QaTime, b.Lots, EventsOf(b));
        }

        private static BatchEvent[] EventsOf(Batch b)
        {
            var list = new List<BatchEvent>();
            RetortSim s = b.Sim;
            for (int t = s.HoldStart; t < s.HoldEnd && t < s.Total; t++)
            {
                if (!BatchRules.IsBelowSetpoint(s.Pv1[t], s.Setpoint)) continue;
                int from = t; double min = s.Pv1[t];
                while (t + 1 < s.HoldEnd && t + 1 < s.Total && BatchRules.IsBelowSetpoint(s.Pv1[t + 1], s.Setpoint)) { t++; min = Math.Min(min, s.Pv1[t]); }
                list.Add(new BatchEvent(b.Start.AddSeconds(from), b.Start.AddSeconds(t), "온도 편차 · 최저", min, 1, "℃", StatusKind.Warn));
            }
            for (int t = s.HoldEnd; t < s.Total; t++)
            {
                if (!BatchRules.IsLowCoolPressure(s.Pressure[t])) continue;
                int from = t; double min = s.Pressure[t];
                while (t + 1 < s.Total && BatchRules.IsLowCoolPressure(s.Pressure[t + 1])) { t++; min = Math.Min(min, s.Pressure[t]); }
                list.Add(new BatchEvent(b.Start.AddSeconds(from), b.Start.AddSeconds(t), "냉각 압력 · 최저", min, 2, "kgf/cm²", StatusKind.Alarm));
            }
            if (s.StopAt >= 0) list.Add(new BatchEvent(b.Start.AddSeconds(s.StopAt), b.Start.AddSeconds(s.StopAt), "이상 정지", null, 0, "", StatusKind.Alarm));
            return list.OrderBy(e => e.Start).ToArray();
        }

        // ---- 샘플 배치: 호기, 시작, 조건 번호, 최종 F0, 편차 초, 냉각 압력 저하, 이상 정지(유지 경과 초, -1 없음), 카트 수, QA(0 미판정 1 출고 2 보류 3 폐기), QA 사번 끝, 판정까지 분, 지금 점유 ----
        private sealed class Spec
        {
            public int Retort; public string Start; public int Cond; public double F0; public int Dev; public bool Dip; public int Stop; public int Carts;
            public int Qa; public string QaId; public int QaDelay; public bool Live;
        }

        private static Spec Sp(int retort, string start, int cond, double f0, int dev, bool dip, int stop, int carts, int qa, string qaId, int delay, bool live = false)
        {
            return new Spec { Retort = retort, Start = start, Cond = cond, F0 = f0, Dev = dev, Dip = dip, Stop = stop, Carts = carts, Qa = qa, QaId = qaId, QaDelay = delay, Live = live };
        }

        private static readonly Spec[] Specs =
        {
            // 11-30 (지금 10:14:10): 1호기 유지 중, 2호기 완료·QA 대기(F0 미달), 3호기 유지 중(편차 38초), 4호기 대기
            Sp(1, "2026-11-30 09:39:50", 0, 9.6, 0, false, -1, 4, 0, null, 0, true),
            Sp(2, "2026-11-30 08:42:10", 0, 5.8, 25, false, -1, 3, 0, null, 0, true),
            Sp(3, "2026-11-30 09:35:20", 1, 9.3, 38, false, -1, 4, 0, null, 0, true),
            Sp(1, "2026-11-30 06:25:30", 0, 8.0, 59, false, -1, 4, 1, "31007", 18),
            Sp(1, "2026-11-30 07:48:00", 0, 9.4, 0, false, -1, 3, 1, "31007", 25),
            Sp(2, "2026-11-30 06:10:20", 1, 8.4, 0, false, -1, 4, 1, "31022", 31),
            Sp(3, "2026-11-30 07:05:40", 1, 10.6, 12, false, -1, 4, 1, "31022", 14),
            Sp(4, "2026-11-30 06:40:00", 2, 6.4, 0, false, -1, 4, 1, "31007", 22),
            Sp(4, "2026-11-30 08:30:15", 2, 5.0, 0, false, -1, 2, 1, "31007", 8),
            // 11-29
            Sp(1, "2026-11-29 10:30:00", 0, 9.5, 0, false, -1, 4, 1, "31007", 20),
            Sp(1, "2026-11-29 13:50:25", 2, 6.3, 21, false, -1, 3, 1, "31022", 35),
            Sp(1, "2026-11-29 15:30:00", 0, 9.9, 0, false, -1, 4, 1, "31022", 16),
            Sp(2, "2026-11-29 10:45:10", 1, 10.2, 0, false, -1, 4, 1, "31007", 27),
            Sp(2, "2026-11-29 14:20:40", 0, 4.1, 0, false, -1, 2, 2, "31007", 11),
            Sp(3, "2026-11-29 13:05:00", 1, 9.7, 60, false, -1, 4, 3, "31022", 19),
            Sp(3, "2026-11-29 15:10:35", 0, 9.1, 0, true, -1, 3, 1, "31022", 42),
            Sp(4, "2026-11-29 11:40:00", 0, 2.1, 0, false, 600, 4, 2, "31007", 23),
            Sp(4, "2026-11-29 14:05:00", 2, 6.1, 0, false, -1, 4, 1, "31007", 15),
            // 11-28
            Sp(1, "2026-11-28 14:10:00", 0, 9.6, 0, false, -1, 4, 1, "31022", 21),
            Sp(2, "2026-11-28 09:30:50", 2, 6.8, 0, false, -1, 3, 1, "31007", 17),
            Sp(3, "2026-11-28 11:15:00", 1, 9.9, 22, false, -1, 4, 1, "31007", 38),
            Sp(3, "2026-11-28 14:40:20", 1, 7.4, 0, false, -1, 4, 3, "31022", 26),
            Sp(4, "2026-11-28 10:05:00", 0, 9.2, 0, false, -1, 2, 1, "31022", 13),
            Sp(4, "2026-11-28 13:00:30", 2, 6.0, 0, false, -1, 4, 1, "31007", 29),
            // 11-27
            Sp(1, "2026-11-27 09:20:00", 0, 9.8, 0, false, -1, 4, 1, "31007", 24),
            Sp(2, "2026-11-27 13:30:10", 1, 10.0, 0, false, -1, 3, 1, "31022", 18),
            Sp(3, "2026-11-27 08:50:00", 2, 5.7, 0, false, -1, 4, 1, "31022", 33),
        };

        private void BuildBatches()
        {
            foreach (Spec s in Specs)
            {
                SterCondition cond = Conditions[s.Cond];
                DateTime start = DateTime.ParseExact(s.Start, "yyyy-MM-dd HH:mm:ss", Inv);
                RetortSim sim = RetortSim.Build(cond, s.F0, s.Dev, s.Dip, s.Stop);
                var verdicts = new[] { QaVerdict.None, QaVerdict.Release, QaVerdict.Hold, QaVerdict.Discard };
                int line = 1 + _batches.Count % 3;
                _batches.Add(new Batch
                {
                    Retort = s.Retort, Cond = cond, Start = start, Sim = sim, CartCount = s.Carts, Live = s.Live, Verdict = verdicts[s.Qa],
                    QaId = s.QaId == null ? null : "EMP-" + s.QaId,
                    QaTime = s.Qa == 0 ? (DateTime?)null : start.AddSeconds(sim.Total).AddMinutes(s.QaDelay),
                    Lots = Enumerable.Range(0, s.Carts).Select(k => start.ToString("yyMMdd", Inv) + line + "-" + (3 + k * 2 + _batches.Count % 5).ToString("00")).ToArray(),
                });
            }
            // 배치 번호: RB + 호기 + yyMMdd + - + 그날 그 호기의 시작 순서
            foreach (var g in _batches.GroupBy(b => new { b.Retort, b.Start.Date }))
            {
                int seq = 0;
                foreach (Batch b in g.OrderBy(x => x.Start))
                    b.BatchNo = "RB" + b.Retort + b.Start.ToString("yyMMdd", Inv) + "-" + (++seq).ToString("00");
            }
        }

        private void BuildCarts()
        {
            DateTime n = SampleNow;
            Add("CT-0312", "2611302-07", 0, n.AddMinutes(-62).AddSeconds(-30), 1440, null);   // 충전 후 62:30
            Add("CT-0315", "2611302-08", 0, n.AddMinutes(-90), 1440, null);                     // 충전 후 90:00 = 한도와 같음 → 통과
            Add("CT-0321", "2611302-09", 0, n.AddMinutes(-48), 1440, null);
            Add("CT-0322", "2611302-10", 0, n.AddMinutes(-47).AddSeconds(-10), 1440, null);
            Add("CT-0331", "2611303-02", 2, n.AddMinutes(-35).AddSeconds(-40), 1320, null);     // 죽: 살균 조건이 다름
            Add("CT-0340", "2611301-11", 0, n.AddMinutes(-92).AddSeconds(-20), 1440, null);     // 90분 초과 → 스캔 거부
            Add("CT-0287", "2611301-04", 1, n.AddMinutes(-200), 1200, "RB1261130-02");          // 이미 배치에 들어감 → 스캔 거부
        }

        private void Add(string barcode, string lot, int cond, DateTime fillEnd, int qty, string used)
        {
            _carts[barcode] = new CartInfo(barcode, lot, ProductNames[cond], Conditions[cond].Code, fillEnd, qty, used);
        }
    }
}
