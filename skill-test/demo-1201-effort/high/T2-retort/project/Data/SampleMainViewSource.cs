using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터(현재 시각 2026-12-01 14:52:10 고정).
    /// 1호기 완료(주의, QA 판정 대기) · 2호기 냉각(압력 알람) · 3호기 유지(온도 편차 알람) · 4호기 대기.
    /// PV 2·F0는 요구사항 식(F0 = Σ 10^((T−121.1)/10) × Δt/60, T = PV 2, Δt = 1초)으로 초 단위 모의 계산한다.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int RampSec = 900, CoolSec = 600, TrendStepSec = 30;   // 승온 15분·냉각 10분은 샘플 가정
        private const double Pv2LagSec = 420;
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 1, 14, 52, 10);
        private static readonly string[] QaBadges = { "EMP-20417", "EMP-20533", "EMP-20621" };

        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();
        private readonly List<BatchRecord> _batches = new List<BatchRecord>();
        private readonly Dictionary<int, StartedBatch> _started = new Dictionary<int, StartedBatch>();

        private sealed class StartedBatch
        {
            public readonly string BatchNo;
            public readonly IList<CartInfo> Carts;
            public readonly DateTime At;
            public StartedBatch(string batchNo, IList<CartInfo> carts, DateTime at) { BatchNo = batchNo; Carts = carts; At = at; }
        }

        private sealed class Sim
        {
            public double Pv1, Pv2, F0;
            public double[] Pv2Trend, F0Trend;
        }

        public SampleMainViewSource()
        {
            var a = SterilConditions.S12130; var b = SterilConditions.S12140; var c = SterilConditions.S11850;
            var d = SampleNow.Date;
            // 진행·완료 카트(이미 살균한 카트)
            AddCart("CT-0381", "2612011-04", a, d.AddHours(12).AddMinutes(58), "RB1261201-02");
            AddCart("CT-0382", "2612011-04", a, d.AddHours(13).AddMinutes(3), "RB1261201-02");
            AddCart("CT-0384", "2612011-05", a, d.AddHours(13).AddMinutes(9), "RB1261201-02");
            AddCart("CT-0385", "2612012-02", b, d.AddHours(13).AddMinutes(12), "RB2261201-02");
            AddCart("CT-0386", "2612012-02", b, d.AddHours(13).AddMinutes(19), "RB2261201-02");
            AddCart("CT-0387", "2612012-03", b, d.AddHours(13).AddMinutes(26), "RB2261201-02");
            AddCart("CT-0388", "2612012-03", b, d.AddHours(13).AddMinutes(31), "RB2261201-02");
            AddCart("CT-0390", "2612013-01", c, d.AddHours(13).AddMinutes(41), "RB3261201-01");
            AddCart("CT-0392", "2612013-01", c, d.AddHours(13).AddMinutes(47), "RB3261201-01");
            AddCart("CT-0377", "2612011-03", a, d.AddHours(11).AddMinutes(35), "RB4261201-02");
            // 투입 후보 카트(현재 14:52:10 기준: CT-0399는 충전 완료 후 정확히 90분, CT-0395는 90분 초과)
            AddCart("CT-0412", "2612011-07", a, d.AddHours(14).AddMinutes(21).AddSeconds(30), null);
            AddCart("CT-0413", "2612011-07", a, d.AddHours(14).AddMinutes(24).AddSeconds(5), null);
            AddCart("CT-0414", "2612012-04", b, d.AddHours(14).AddMinutes(30), null);
            AddCart("CT-0399", "2612011-06", a, d.AddHours(13).AddMinutes(22).AddSeconds(10), null);
            AddCart("CT-0395", "2612011-06", a, d.AddHours(12).AddMinutes(58).AddSeconds(20), null);

            BuildTodayBatches();
            BuildHistory();
        }

        public DateTime Now { get { return SampleNow; } }

        private void AddCart(string no, string lot, SterilCondition cond, DateTime filledAt, string sterilizedBatchNo)
        {
            _carts[no] = new CartInfo(no, lot, cond, filledAt, sterilizedBatchNo);
        }

        public CartInfo FindCart(string cartNo)
        {
            CartInfo cart;
            return _carts.TryGetValue(cartNo, out cart) ? cart : null;
        }

        // ── 살균기 현황 ─────────────────────────────────────────────

        public IList<RetortSnapshot> GetRetorts()
        {
            var list = new List<RetortSnapshot>();
            var rec1 = FindBatch("RB1261201-02");
            // 1호기: 완료(3300초 = 승온 900 + 유지 1800 + 냉각 600), 유지 중 PV 1 이탈 12초 → F0 주의
            list.Add(Build(1, SterilConditions.S12130, "RB1261201-02", CartsOf("RB1261201-02"), rec1.StartedAt, 3300, 2.8, 12, null, null, rec1.Verdict));
            // 2호기: 냉각 300초째, 압력 0.82(하한 미만 알람)
            list.Add(Build(2, SterilConditions.S12140, "RB2261201-02", CartsOf("RB2261201-02"), SampleNow.AddSeconds(-3600), 3600, 3.4, 0, 0.82, null, null));
            // 3호기: 유지 1500초째, PV 1 117.8(살균 118.0 미만) · 편차 누적 38초
            list.Add(Build(3, SterilConditions.S11850, "RB3261201-01", CartsOf("RB3261201-01"), SampleNow.AddSeconds(-2400), 2400, 3.0, 38, null, 117.8, null));
            StartedBatch sb;
            if (_started.TryGetValue(4, out sb))
                list.Add(Build(4, sb.Carts[0].Condition, sb.BatchNo, sb.Carts, sb.At, 0, 3.0, 0, null, null, null));
            else
                list.Add(new RetortSnapshot(4, RetortStep.Idle, "", null, new CartInfo[0], null, 0, 0, 0, null, null, null, null, false, null, new double[0], new double[0]));
            return list;
        }

        private IList<CartInfo> CartsOf(string batchNo)
        {
            var carts = new List<CartInfo>();
            foreach (var c in _carts.Values) if (c.SterilizedBatchNo == batchNo) carts.Add(c);
            carts.Sort((x, y) => string.CompareOrdinal(x.CartNo, y.CartNo));
            return carts;
        }

        private RetortSnapshot Build(int no, SterilCondition cond, string batchNo, IList<CartInfo> carts, DateTime startedAt, int elapsed,
            double pv2Offset, int deviationSec, double? pressureOverride, double? pv1Override, string judgement)
        {
            int hold = cond.HoldMinutes * 60, total = RampSec + hold + CoolSec;
            var sim = Simulate(cond, elapsed, pv2Offset);
            string step = elapsed >= total ? RetortStep.Done : elapsed < RampSec ? RetortStep.Ramp : elapsed < RampSec + hold ? RetortStep.Hold : RetortStep.Cool;
            int holdElapsed = Math.Max(0, Math.Min(hold, elapsed - RampSec));
            double pressure = step == RetortStep.Done ? 0.05 : step == RetortStep.Ramp ? 0.30 + 1.90 * elapsed / RampSec : 2.20;
            return new RetortSnapshot(no, step, batchNo, cond, carts, startedAt, elapsed, holdElapsed, deviationSec,
                pv1Override ?? sim.Pv1, sim.Pv2, pressureOverride ?? pressure, sim.F0, false, judgement, sim.Pv2Trend, sim.F0Trend);
        }

        /// <summary>1초 단위 모의. PV 1은 승온·유지·냉각 프로파일, PV 2(냉점)는 PV 1을 지연해 따라가며 유지 중 오프셋만큼 낮다.</summary>
        private static Sim Simulate(SterilCondition cond, int elapsed, double pv2Offset)
        {
            int hold = cond.HoldMinutes * 60;
            double pv2 = 25, f0 = 0, pv1 = 25;
            var t2 = new List<double>(); var tf = new List<double>();
            for (int t = 1; t <= elapsed; t++)
            {
                pv1 = t <= RampSec ? 25 + (cond.TempC - 25) * t / RampSec
                    : t <= RampSec + hold ? cond.TempC
                    : cond.TempC - (cond.TempC - 40) * (t - RampSec - hold) / CoolSec;
                pv2 += (pv1 - (t > RampSec ? pv2Offset : 0) - pv2) / Pv2LagSec;
                f0 += Math.Pow(10, (pv2 - 121.1) / 10) / 60;
                if (t % TrendStepSec == 0 || t == elapsed) { t2.Add(pv2); tf.Add(f0); }
            }
            return new Sim { Pv1 = pv1, Pv2 = pv2, F0 = f0, Pv2Trend = t2.ToArray(), F0Trend = tf.ToArray() };
        }

        // ── 이벤트 ─────────────────────────────────────────────────

        public IList<EventRow> GetRecentEvents()
        {
            var d = SampleNow.Date;
            Func<int, int, int, DateTime> at = (h, m, s) => d.AddHours(h).AddMinutes(m).AddSeconds(s);
            return new List<EventRow>
            {
                new EventRow(at(14, 51, 32), 3, StatusKind.Alarm, "온도 편차 하한 미만 117.8 ℃ (살균 118.0)"),
                new EventRow(at(14, 49, 33), 2, StatusKind.Alarm, "냉각 압력 하한 미만 0.82 kgf/cm² (하한 1.00)"),
                new EventRow(at(14, 35, 5), 1, StatusKind.Warn, "배치 완료 F0 7.5 분 (목표 8.0 미만)"),
                new EventRow(at(14, 12, 10), 3, StatusKind.Run, "배치 시작 RB3261201-01 · 카트 2대"),
                new EventRow(at(14, 8, 52), 1, StatusKind.Run, "온도 정상 복귀 121.1 ℃"),
                new EventRow(at(14, 8, 40), 1, StatusKind.Alarm, "온도 편차 하한 미만 120.9 ℃ (살균 121.1)"),
                new EventRow(at(13, 52, 10), 2, StatusKind.Run, "배치 시작 RB2261201-02 · 카트 4대"),
                new EventRow(at(13, 40, 5), 1, StatusKind.Run, "배치 시작 RB1261201-02 · 카트 3대"),
                new EventRow(at(12, 58, 3), 4, StatusKind.Info, "QA 판정 출고 가능 RB4261201-02 (EMP-20417)"),
                new EventRow(at(12, 31, 20), 4, StatusKind.Run, "배치 완료 F0 8.4 분"),
                new EventRow(at(12, 18, 44), 2, StatusKind.Warn, "배치 완료 F0 8.0 분 (목표 10.0 미만)"),
            };
        }

        public IList<EventRow> GetBatchEvents(string batchNo)
        {
            var rec = FindBatch(batchNo);
            var list = new List<EventRow>();
            if (rec == null) return list;
            var cond = rec.Condition;
            list.Add(new EventRow(rec.StartedAt, rec.RetortNo, StatusKind.Run, "배치 시작 · 카트 " + rec.CartCount + "대"));
            if (rec.DeviationSec > 0)
            {
                var dev = rec.StartedAt.AddSeconds(RampSec + 815);
                list.Add(new EventRow(dev, rec.RetortNo, StatusKind.Alarm, "온도 편차 하한 미만 " + (cond.TempC - 0.2).ToString("0.0") + " ℃ (살균 " + cond.TempC.ToString("0.0") + ")"));
                list.Add(new EventRow(dev.AddSeconds(rec.DeviationSec), rec.RetortNo, StatusKind.Run, "온도 정상 복귀 " + cond.TempC.ToString("0.0") + " ℃"));
            }
            if (rec.AbnormalStop) list.Add(new EventRow(rec.FinishedAt, rec.RetortNo, StatusKind.Alarm, "이상 정지 (비상 정지 스위치)"));
            string why;
            var v = RetortRules.AutoVerdictOf(rec.FinalF0, cond, rec.DeviationSec, rec.AbnormalStop, out why);
            list.Add(new EventRow(rec.FinishedAt.AddSeconds(rec.AbnormalStop ? 6 : 0), rec.RetortNo, RetortRules.ToStatus(v),
                (rec.AbnormalStop ? "배치 중단" : "배치 완료") + " F0 " + rec.FinalF0.ToString("0.0") + " 분" + (v == AutoVerdict.Caution ? " (목표 " + cond.TargetF0.ToString("0.0") + " 미만)" : v == AutoVerdict.Hold && !rec.AbnormalStop ? " (" + why + ")" : "")));
            return list;
        }

        // ── 동작 ───────────────────────────────────────────────────

        public string StartBatch(int retortNo, IList<CartInfo> carts)
        {
            int seq = 0;
            string prefix = "RB" + retortNo + SampleNow.ToString("yyMMdd") + "-";
            foreach (var b in _batches)
                if (b.BatchNo.StartsWith(prefix)) seq = Math.Max(seq, int.Parse(b.BatchNo.Substring(prefix.Length)));
            string batchNo = prefix + (seq + 1).ToString("00");
            _started[retortNo] = new StartedBatch(batchNo, carts, SampleNow);
            return batchNo;
        }

        public BatchRecord GetCompletedBatch(int retortNo)
        {
            foreach (var r in GetRetorts())
                if (r.No == retortNo && r.Step == RetortStep.Done) return FindBatch(r.BatchNo);
            return null;
        }

        public bool IsQaBadge(string badge)
        {
            return Array.IndexOf(QaBadges, badge) >= 0;
        }

        public void SaveJudgement(string batchNo, string verdict, string note, string qaId)
        {
            for (int i = 0; i < _batches.Count; i++)
            {
                var b = _batches[i];
                if (b.BatchNo != batchNo) continue;
                _batches[i] = new BatchRecord(b.BatchNo, b.RetortNo, b.ConditionCode, b.CartCount, b.StartedAt, b.FinishedAt, b.FinalF0,
                    b.DeviationSec, b.AbnormalStop, verdict, note, qaId, SampleNow);
            }
        }

        public IList<BatchRecord> SearchBatches(DateTime from, DateTime to, int retortNo, string product, string verdict)
        {
            var rows = new List<BatchRecord>();
            foreach (var b in _batches)
            {
                if (b.FinishedAt.Date < from.Date || b.FinishedAt.Date > to.Date) continue;
                if (retortNo != 0 && b.RetortNo != retortNo) continue;
                if (product != null && b.Product != product) continue;
                if (verdict != null && (b.Verdict ?? "판정 대기") != verdict) continue;
                rows.Add(b);
            }
            rows.Sort((x, y) => y.FinishedAt.CompareTo(x.FinishedAt));
            return rows;
        }

        private BatchRecord FindBatch(string batchNo)
        {
            foreach (var b in _batches) if (b.BatchNo == batchNo) return b;
            return null;
        }

        // ── 기록 샘플 ──────────────────────────────────────────────

        private void BuildTodayBatches()
        {
            var d = SampleNow.Date;
            var a = SterilConditions.S12130; var b = SterilConditions.S12140;
            var sim1 = Simulate(a, 3300, 2.8);
            _batches.Add(new BatchRecord("RB1261201-01", 1, a.Code, 3, d.AddHours(8).AddMinutes(10).AddSeconds(20), d.AddHours(9).AddMinutes(5).AddSeconds(20), 8.6, 0, false,
                Verdicts.Release, "", QaBadges[0], d.AddHours(9).AddMinutes(31).AddSeconds(40)));
            _batches.Add(new BatchRecord("RB4261201-01", 4, a.Code, 2, d.AddHours(9).AddMinutes(15), d.AddHours(10).AddMinutes(2).AddSeconds(44), 2.9, 0, true,
                Verdicts.Hold, "비상 정지 스위치 작동 · 재살균 불가", QaBadges[1], d.AddHours(10).AddMinutes(40).AddSeconds(12)));
            _batches.Add(new BatchRecord("RB2261201-01", 2, b.Code, 4, d.AddHours(10).AddMinutes(53).AddSeconds(44), d.AddHours(12).AddMinutes(18).AddSeconds(44), 8.0, 0, false,
                Verdicts.Release, "F0 최소 이상 · 카트 온도 기록 확인", QaBadges[0], d.AddHours(12).AddMinutes(41).AddSeconds(2)));
            _batches.Add(new BatchRecord("RB4261201-02", 4, a.Code, 2, d.AddHours(11).AddMinutes(8).AddSeconds(20), d.AddHours(12).AddMinutes(31).AddSeconds(20), 8.4, 0, false,
                Verdicts.Release, "", QaBadges[0], d.AddHours(12).AddMinutes(58).AddSeconds(3)));
            // 1호기 현재 배치: 모의 계산 F0와 같은 값, 아직 QA 판정 전
            _batches.Add(new BatchRecord("RB1261201-02", 1, a.Code, 3, d.AddHours(13).AddMinutes(40).AddSeconds(5), d.AddHours(14).AddMinutes(35).AddSeconds(5), sim1.F0, 12, false,
                null, "", null, null));
        }

        private void BuildHistory()
        {
            int i = 0;
            for (int back = 7; back >= 1; back--)
            {
                var day = SampleNow.Date.AddDays(-back);
                for (int r = 1; r <= 4; r++)
                {
                    int count = back == 3 ? 2 : 2 + (back + r) % 2;   // 11-28은 정기 점검일이라 호기당 2건
                    for (int seq = 1; seq <= count; seq++, i++) AddHistoryBatch(i, day, r, seq);
                }
            }
        }

        private void AddHistoryBatch(int i, DateTime day, int retort, int seq)
        {
            var cond = SterilConditions.All[(retort + seq + day.Day) % 3];
            bool abnormal = i % 29 == 13;
            int dev = i % 5 == 1 ? 8 + i % 20 : 0;
            double f0;
            if (abnormal) f0 = Math.Round(cond.MinF0 * 0.45 + (i % 5) / 10.0, 1);
            else if (i % 19 == 7) { dev = 65 + i % 20; f0 = cond.TargetF0 + 0.3; }
            else if (i % 23 == 11) f0 = Math.Round(cond.MinF0 - 0.4, 1);
            else if (i % 9 == 2) f0 = cond.MinF0;
            else if (i % 7 == 3) f0 = Math.Round(cond.MinF0 + (cond.TargetF0 - cond.MinF0) * 0.6, 1);
            else if (i % 17 == 4) f0 = cond.TargetF0;
            else f0 = Math.Round(cond.TargetF0 + 0.2 + (i * 3 % 7) / 10.0, 1);

            var start = day.AddHours(7.5).AddMinutes((seq - 1) * 105 + retort * 7).AddSeconds(i * 17 % 60);
            var end = start.AddMinutes(abnormal ? 40 : 25 + cond.HoldMinutes).AddSeconds(i * 13 % 50);
            string why;
            var auto = RetortRules.AutoVerdictOf(f0, cond, dev, abnormal, out why);
            string verdict = auto == AutoVerdict.Normal ? Verdicts.Release
                : auto == AutoVerdict.Caution ? (i % 2 == 0 ? Verdicts.Release : Verdicts.Hold)
                : (i % 2 == 0 ? Verdicts.Hold : Verdicts.Scrap);
            string note = auto == AutoVerdict.Caution && verdict == Verdicts.Release ? "F0 최소 이상 · 출고 가능 확인" : "";
            string badge = QaBadges[i % QaBadges.Length];
            _batches.Add(new BatchRecord("RB" + retort + day.ToString("yyMMdd") + "-" + seq.ToString("00"), retort, cond.Code,
                1 + (i * 5 % 4), start, end, f0, dev, abnormal, verdict, note, badge, end.AddMinutes(20 + i * 11 % 50)));
        }
    }
}
