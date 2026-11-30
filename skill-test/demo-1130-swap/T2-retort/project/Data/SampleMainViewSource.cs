using System;
using System.Collections.Generic;
using APC.UI.Theming;
using RetortBatchRecorder.Domain;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플. 온도·F0 추이는 PV 1 곡선에서 냉점(PV 2)을 1초씩 따라가며 같은 F0 식으로 누적해 만든다
    /// (현재값·추이 마지막 점·표가 서로 맞는다). 기준 시각은 2026-11-30 14:30:00 고정.
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int RampSec = 1500, CoolSec = 1200;
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 14, 30, 0);

        private readonly UnitSnapshot[] _units;
        private readonly List<EventRow> _events = new List<EventRow>();
        private readonly List<BatchRecord> _batches = new List<BatchRecord>();
        private readonly Dictionary<string, Cart> _carts = new Dictionary<string, Cart>();
        private readonly HashSet<string> _sterilized = new HashSet<string>();

        public SampleMainViewSource()
        {
            var s30 = Sterilization.Conditions[0];
            var s40 = Sterilization.Conditions[1];
            var s50 = Sterilization.Conditions[2];
            _units = new[]
            {
                Idle(1),
                Simulate(2, s30, "RB2261130-03", new[] { "CT-0388", "CT-0389", "CT-0390" }, 700, RampSec + 1500, 2.15, 38),
                Simulate(3, s40, "RB3261130-03", new[] { "CT-0391", "CT-0392" }, 800, RampSec + 2400 + 400, 0.82, 0),
                Simulate(4, s50, "RB4261130-03", new[] { "CT-0301", "CT-0302", "CT-0303", "CT-0304" }, 1060, RampSec + 3000 + CoolSec, 1.12, 12),
            };
            BuildCarts();
            BuildEvents();
            BuildBatches();
        }

        public DateTime Now { get { return SampleNow; } }
        public IList<UnitSnapshot> GetUnits() { return _units; }

        public IList<EventRow> GetRecentEvents()
        {
            var list = new List<EventRow>();
            foreach (var e in _events) if (e.Text != "냉각 시작" && e.Text != "유지 시작") list.Add(e);   // 단계 전환은 호기 현황 표가 보여 준다
            list.Sort((a, b) => b.Time.CompareTo(a.Time));
            return list;
        }

        public Cart FindCart(string code)
        {
            Cart c;
            return _carts.TryGetValue(code, out c) ? c : null;
        }

        public string StartBatch(int unit, string conditionCode, IList<string> cartCodes)
        {
            var cond = Sterilization.Find(conditionCode);
            int seq = 0;
            string prefix = "RB" + unit + SampleNow.ToString("yyMMdd") + "-";
            foreach (var b in _batches) if (b.BatchNo.StartsWith(prefix)) seq = Math.Max(seq, int.Parse(b.BatchNo.Substring(prefix.Length)));
            foreach (var u in _units) if (u.BatchNo != null && u.BatchNo.StartsWith(prefix)) seq = Math.Max(seq, int.Parse(u.BatchNo.Substring(prefix.Length)));
            string batchNo = prefix + (seq + 1).ToString("00");
            var codes = new string[cartCodes.Count];
            cartCodes.CopyTo(codes, 0);
            foreach (var c in codes) _sterilized.Add(c);
            _units[unit - 1] = Simulate(unit, cond, batchNo, codes, 800, 0, 1.80, 0);
            _events.Add(new EventRow(SampleNow, unit, StatusKind.Info, "배치 시작 " + batchNo + " (카트 " + codes.Length + "대)"));
            return batchNo;
        }

        public BatchRecord GetPendingJudge(int unit)
        {
            if (_units[unit - 1].Stage != Stage.Done) return null;
            foreach (var b in _batches) if (b.Unit == unit && b.Decision.Length == 0) return b;
            return null;
        }

        public string FindQaName(string badge)
        {
            if (badge == "EMP-10231") return "정민수";
            if (badge == "EMP-10244") return "한지연";
            return null;   // EMP-20517(작업자) 등 QA 권한 없는 사원증
        }

        public void SubmitJudgement(string batchNo, string decision, string remark, string qaName)
        {
            for (int i = 0; i < _batches.Count; i++)
            {
                if (_batches[i].BatchNo != batchNo) continue;
                int unit = _batches[i].Unit;
                _batches[i] = _batches[i].Judged(decision, qaName, SampleNow);
                _units[unit - 1] = Idle(unit);
                _events.Add(new EventRow(SampleNow, unit, StatusKind.Info, "QA 판정 " + batchNo + " " + decision));
                return;
            }
        }

        public IList<BatchRecord> SearchBatches(BatchFilter f)
        {
            var list = new List<BatchRecord>();
            foreach (var b in _batches)
            {
                if (b.Started.Date < f.From.Date || b.Started.Date > f.To.Date) continue;
                if (f.Unit != 0 && b.Unit != f.Unit) continue;
                if (f.ConditionCode.Length > 0 && b.Condition.Code != f.ConditionCode) continue;
                if (f.Decision.Length > 0 && b.Decision != (f.Decision == "미판정" ? "" : f.Decision)) continue;
                list.Add(b);
            }
            list.Sort((a, b) => b.Started.CompareTo(a.Started));
            return list;
        }

        // ---- 샘플 생성 ----

        private static UnitSnapshot Idle(int n)
        {
            return new UnitSnapshot(n, Stage.Idle, null, null, null, double.NaN, double.NaN, double.NaN, double.NaN, 0, 0, false, null, null);
        }

        private static double Pv1At(SterilCondition c, int t)
        {
            int hold = c.HoldMinutes * 60;
            if (t <= RampSec) return 30 + (c.Temp - 30) * t / RampSec;
            if (t <= RampSec + hold) return c.Temp;
            return c.Temp - (c.Temp - 35) * (t - RampSec - hold) / CoolSec;
        }

        private static UnitSnapshot Simulate(int n, SterilCondition c, string batchNo, string[] carts, double tau, int elapsed, double pressure, int dev)
        {
            int hold = c.HoldMinutes * 60;
            double t2 = 30, f0 = 0;
            var pv = new List<double> { t2 };
            var f = new List<double> { f0 };
            for (int t = 1; t <= elapsed; t++)
            {
                t2 += (Pv1At(c, t) - t2) / tau;
                f0 += Sterilization.F0Step(t2);
                if (t % 30 == 0 && t != elapsed) { pv.Add(t2); f.Add(f0); }
            }
            if (elapsed > 0) { pv.Add(t2); f.Add(f0); }
            Stage stage = elapsed >= RampSec + hold + CoolSec ? Stage.Done
                : elapsed > RampSec + hold ? Stage.Cool
                : elapsed > RampSec ? Stage.Hold : Stage.Ramp;
            int holdElapsed = Math.Max(0, Math.Min(hold, elapsed - RampSec));
            return new UnitSnapshot(n, stage, c, batchNo, carts, Pv1At(c, elapsed), t2, pressure, f0, holdElapsed, dev, false,
                pv.ToArray(), f.ToArray());
        }

        private void BuildCarts()
        {
            Add("CT-0412", "2611302-07", "S121-30", 13, 55); Add("CT-0413", "2611302-08", "S121-30", 14, 2);
            Add("CT-0414", "2611302-09", "S121-30", 14, 9); Add("CT-0415", "2611302-10", "S121-30", 14, 15);
            Add("CT-0416", "2611302-11", "S121-30", 14, 20);
            Add("CT-0420", "2611301-04", "S121-40", 14, 5); Add("CT-0421", "2611301-05", "S121-40", 14, 10);
            Add("CT-0431", "2611303-02", "S118-50", 12, 40);   // 110분 경과 → 거부
            Add("CT-0432", "2611303-03", "S118-50", 13, 0);    // 정확히 90분 → 통과(초과만 거부)
            foreach (var u in _units) foreach (var code in u.Carts) { Add(code, "2611301-01", u.Condition.Code, 11, 30); _sterilized.Add(code); }
            foreach (var code in _sterilized) _carts[code] = new Cart(code, _carts[code].Lot, _carts[code].ConditionCode, _carts[code].FilledAt, true);
        }

        private void Add(string code, string lot, string cond, int h, int m)
        {
            _carts[code] = new Cart(code, lot, cond, new DateTime(2026, 11, 30, h, m, 0), false);
        }

        private void E(int h, int m, int s, int unit, StatusKind kind, string text)
        {
            _events.Add(new EventRow(new DateTime(2026, 11, 30, h, m, s), unit, kind, text));
        }

        private void BuildEvents()
        {
            E(14, 26, 48, 3, StatusKind.Alarm, "냉각 압력 저하 0.82 kgf/cm² (하한 1.00)");
            E(14, 25, 0, 4, StatusKind.Warn, "배치 완료 · F0 5.3 분 (목표 6.0)");
            E(14, 23, 20, 3, StatusKind.Info, "냉각 시작");
            E(14, 16, 23, 2, StatusKind.Run, "온도 편차 복귀 PV 1 121.1 ℃ (누적 38초)");
            E(14, 16, 12, 2, StatusKind.Warn, "온도 편차 시작 PV 1 120.9 ℃ (살균 121.1)");
            E(14, 9, 57, 2, StatusKind.Run, "온도 편차 복귀 PV 1 121.1 ℃ (누적 27초)");
            E(14, 9, 30, 2, StatusKind.Warn, "온도 편차 시작 PV 1 120.8 ℃ (살균 121.1)");
            E(14, 5, 41, 1, StatusKind.Info, "QA 판정 RB1261130-03 출고 가능");
            E(14, 5, 0, 2, StatusKind.Info, "유지 시작");
            E(14, 5, 0, 4, StatusKind.Info, "냉각 시작");
            E(13, 42, 30, 4, StatusKind.Run, "온도 편차 복귀 PV 1 118.0 ℃ (누적 12초)");
            E(13, 42, 18, 4, StatusKind.Warn, "온도 편차 시작 PV 1 117.8 ℃ (살균 118.0)");
            E(13, 43, 20, 3, StatusKind.Info, "유지 시작");
            E(13, 40, 0, 2, StatusKind.Info, "배치 시작 RB2261130-03 (카트 3대)");
            E(13, 35, 0, 1, StatusKind.Run, "배치 완료 · F0 8.9 분 (목표 8.0)");
            E(13, 21, 44, 1, StatusKind.Run, "냉각 압력 정상 복귀 1.00 kgf/cm²");
            E(13, 21, 20, 1, StatusKind.Alarm, "냉각 압력 저하 0.94 kgf/cm² (하한 1.00)");
            E(13, 18, 20, 3, StatusKind.Info, "배치 시작 RB3261130-03 (카트 2대)");
            E(13, 15, 0, 4, StatusKind.Info, "유지 시작");
            E(12, 50, 0, 4, StatusKind.Info, "배치 시작 RB4261130-03 (카트 4대)");
            E(12, 20, 0, 1, StatusKind.Info, "배치 시작 RB1261130-03 (카트 4대)");
        }

        // 지난 12일 + 오늘 배치 기록. 오늘 4호기 -03(F0 5.3)은 호기 현황의 완료·미판정 배치와 같다.
        private void BuildBatches()
        {
            double[] delta = { 1.4, 0.8, 2.1, 0.3, -0.4, 1.1, -2.0, 0.6, -1.6, 1.9, 0.2, -2.6, 1.0 };
            int[] dev = { 0, 0, 0, 12, 0, 0, 25, 0, 0, 41, 0, 60, 0, 8 };
            string[] qa = { "정민수", "한지연" };
            int[] todayCount = { 3, 2, 2, 3 };
            int idx = 0;
            for (int d = 12; d >= 0; d--)
            {
                var day = SampleNow.Date.AddDays(-d);
                for (int u = 1; u <= 4; u++)
                {
                    int count = d == 0 ? todayCount[u - 1] : 2 + (day.Day + u) % 2 + (d == 2 && u <= 3 ? 1 : 0);
                    for (int k = 0; k < count; k++, idx++)
                    {
                        var c = Sterilization.Conditions[(day.Day + u + k) % 3];
                        if (d == 0 && u == 2 && k == 1) c = Sterilization.Conditions[0];
                        var start = day.AddMinutes(6 * 60 + 30 + u * 7 + k * 125 + day.Day * 3 % 20);
                        double f0 = Math.Round(c.TargetF0 + delta[idx % delta.Length], 1);
                        int devSec = dev[(idx * 3) % dev.Length];
                        string no = "RB" + u + day.ToString("yyMMdd") + "-" + (k + 1).ToString("00");
                        AddBatch(no, u, c, 2 + (day.Day * u + k) % 3, start, f0, devSec, idx, qa);
                    }
                }
            }
            Override("RB4261130-02", 3.1, 0, "폐기");
            Override("RB1261130-03", 8.9, 0, "출고 가능");
            Override("RB2261130-02", 8.4, 25, "출고 가능");
            // 오늘 4호기 -03: 호기 현황의 완료·미판정 배치(PLC에서 받은 값). 이벤트 목록은 같은 호기·시간대 이벤트.
            var snap = _units[3];
            var started = new DateTime(2026, 11, 30, 12, 50, 0);
            var finished = new DateTime(2026, 11, 30, 14, 25, 0);
            var ev = _events.FindAll(e => e.Unit == 4 && e.Time >= started && e.Time <= finished);
            ev.Sort((x, y) => x.Time.CompareTo(y.Time));
            _batches.RemoveAll(b => b.BatchNo == "RB4261130-03");
            _batches.Add(new BatchRecord("RB4261130-03", 4, snap.Condition, 4, started, finished, snap.F0, snap.DeviationSec,
                "", "", null, ev.ToArray()));
        }

        private void AddBatch(string no, int unit, SterilCondition c, int carts, DateTime start, double f0, int devSec, int idx, string[] qa)
        {
            var finish = start.AddMinutes(25 + c.HoldMinutes + 20);
            var state = Sterilization.StateOf(f0, c, devSec, false);
            string decision = state == BatchState.AutoHold ? (idx % 2 == 0 ? "보류" : "폐기") : "출고 가능";
            var judged = finish.AddMinutes(15 + idx * 13 % 50);
            if (judged >= SampleNow) judged = SampleNow.AddMinutes(-1);
            _batches.Add(new BatchRecord(no, unit, c, carts, start, finish, f0, devSec, decision, qa[idx % 2], judged, null));
        }

        private void Override(string no, double f0, int devSec, string decision)
        {
            int i = _batches.FindIndex(b => b.BatchNo == no);
            var b0 = _batches[i];
            var c = b0.Condition;
            if (no == "RB1261130-03") c = Sterilization.Conditions[0];
            var start = no == "RB1261130-03" ? new DateTime(2026, 11, 30, 12, 20, 0) : b0.Started;
            var finish = start.AddMinutes(25 + c.HoldMinutes + 20);
            var judged = no == "RB1261130-03" ? new DateTime(2026, 11, 30, 14, 5, 41) : b0.JudgedAt;
            _batches[i] = new BatchRecord(no, b0.Unit, c, no == "RB1261130-03" ? 4 : b0.CartCount, start, finish, f0, devSec, decision, b0.QaName, judged, null);
        }
    }
}
