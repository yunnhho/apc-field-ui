using System;
using System.Collections.Generic;
using System.Linq;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 현재 시각은 2026-11-30 09:20:00 고정(살균기 4대 상태·카트·기록이 이 시각에 맞는다).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 9, 20, 0);
        private static readonly string[] QaBadges = { "EMP-31007", "EMP-31022" };

        private readonly Dictionary<string, SterCondition> _conditions = new Dictionary<string, SterCondition>
        {
            { "S121-30", new SterCondition { Code = "S121-30", Temp = 121.1, HoldMinutes = 30, TargetF0 = 8.0, MinF0 = 6.0 } },
            { "S121-40", new SterCondition { Code = "S121-40", Temp = 121.1, HoldMinutes = 40, TargetF0 = 10.0, MinF0 = 8.0 } },
            { "S118-50", new SterCondition { Code = "S118-50", Temp = 118.0, HoldMinutes = 50, TargetF0 = 6.0, MinF0 = 5.0 } },
        };

        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();
        private readonly RetortState[] _retorts;
        private readonly List<BatchRecord> _batches = new List<BatchRecord>();
        private int _batchSerial = 1;

        public SampleMainViewSource()
        {
            AddCarts();
            _retorts = new[] { Idle(1), Holding2(), Holding3(), Done4() };
            _batches.Add(Done4Record());
            AddHistory();
        }

        public DateTime Now() { return SampleNow; }

        public SterCondition GetCondition(string code)
        {
            SterCondition c;
            return code != null && _conditions.TryGetValue(code, out c) ? c : null;
        }

        public RetortState[] GetRetorts() { return _retorts; }

        public CartInfo LookupCart(string cart)
        {
            CartInfo info;
            return _carts.TryGetValue(cart, out info) ? info : null;
        }

        public string[] GetPendingCarts(int retort)
        {
            return retort == 1 ? new[] { "CT-0312", "CT-0315" } : new string[0];
        }

        public string StartBatch(int retort, string[] carts)
        {
            // 실제 구현: 배치 번호 발번 + PLC에 시작 지령. 샘플은 상태만 바꾼다.
            RetortState r = _retorts[retort - 1];
            CartInfo first = LookupCart(carts[0]);
            string no = "RB" + retort + SampleNow.ToString("yyMMdd") + "-" + (++_batchSerial).ToString("00");
            r.Stage = RetortStage.Heating;
            r.BatchNo = no;
            r.ProductName = first.ProductName;
            r.SterCode = first.SterCode;
            r.Carts = carts;
            r.Qty = carts.Sum(c => LookupCart(c).Qty);
            r.StartTime = SampleNow;
            r.TempSeries = new double[0];
            r.F0Series = new double[0];
            r.XLabels = new string[0];
            r.Pv1 = 30.0; r.Pv2 = 30.0; r.Pressure = 1.00; r.F0 = 0; r.DeviationSec = 0; r.HoldElapsedSec = 0;
            foreach (string c in carts) LookupCart(c).UsedBatch = no;
            return no;
        }

        public RetortEvent[] GetRecentEvents()
        {
            // 진행 중인 3호기 편차(20초째, 앞 편차 22초 + 20초 = 누적 42초)와 지난 3일의 기록 이벤트
            var list = new List<RetortEvent>
            {
                new RetortEvent { Start = SampleNow.AddSeconds(-20), Retort = 3, BatchNo = "RB3261130-01", Item = "온도 편차 · 최저(℃)", Extreme = 117.6, Decimals = 1, IsAlarm = true },
                new RetortEvent { Start = SampleNow.AddSeconds(-(16 * 60 + 19)), End = SampleNow.AddSeconds(-(16 * 60 + 19) + 22), Retort = 3, BatchNo = "RB3261130-01",
                    Item = "온도 편차 · 최저(℃)", Extreme = 117.8, Decimals = 1, IsAlarm = true },
            };
            list.AddRange(_batches.SelectMany(b => b.Events).Where(e => e.Start >= SampleNow.AddHours(-96)));
            return list.OrderByDescending(e => e.Start).Take(13).ToArray();   // 최근 13건
        }

        public BatchRecord GetPendingBatch(int retort)
        {
            RetortState r = _retorts[retort - 1];
            if (r.Stage != RetortStage.Done) return null;
            return _batches.FirstOrDefault(b => b.BatchNo == r.BatchNo && b.Verdict == "");
        }

        public bool IsQaBadge(string badge) { return QaBadges.Contains(badge); }

        public void SubmitJudgement(string batchNo, string verdict, string remark, string qaBadge, DateTime decidedAt)
        {
            // 실제 구현: ERP ZFD_STER_RESULT_S (배치, Lot 목록, F0, 판정, QA 사번, 판정 일시) 전송.
            BatchRecord b = _batches.First(x => x.BatchNo == batchNo);
            b.Verdict = verdict;
            b.Qa = qaBadge;
            b.DecidedAt = decidedAt;
        }

        public BatchRecord[] SearchBatches(HistoryFilter f)
        {
            return _batches
                .Where(b => b.Start.Date >= f.From.Date && b.Start.Date <= f.To.Date)
                .Where(b => f.Retort == 0 || b.Retort == f.Retort)
                .Where(b => string.IsNullOrEmpty(f.Product) || b.ProductName == f.Product)
                .Where(b => string.IsNullOrEmpty(f.Verdict) || (f.Verdict == "미판정" ? b.Verdict == "" : b.Verdict == f.Verdict))
                .OrderByDescending(b => b.Start).ToArray();
        }

        public string[] GetProductNames()
        {
            return _carts.Values.Select(c => c.ProductName).Distinct().OrderBy(n => n).ToArray();
        }

        // ---- 카트 ----

        private void AddCarts()
        {
            Cart("CT-0312", "2611302-07", Curry1, "S121-30", "08:42:10", 1440, null);
            Cart("CT-0315", "2611302-08", Curry1, "S121-30", "08:50:42", 1440, null);
            Cart("CT-0318", "2611302-09", Curry1, "S121-30", "09:01:15", 1440, null);
            Cart("CT-0322", "2611302-10", Curry1, "S121-30", "09:08:30", 1440, null);
            Cart("CT-0402", "2611303-02", Curry2, "S121-40", "08:55:00", 1080, null);
            Cart("CT-0290", "2611301-12", Curry1, "S121-30", "07:38:05", 1440, null);   // 충전 후 90분 초과
            Cart("CT-0301", "2611301-05", Curry1, "S121-30", "08:03:20", 1440, "RB2261130-02");
            Cart("CT-0305", "2611301-06", Curry1, "S121-30", "08:11:48", 1440, "RB2261130-02");
            Cart("CT-0288", "2611301-09", Porridge, "S118-50", "07:55:14", 1200, "RB3261130-01");
            Cart("CT-0291", "2611301-10", Porridge, "S118-50", "08:02:36", 1200, "RB3261130-01");
            Cart("CT-0297", "2611301-11", Porridge, "S118-50", "08:09:02", 1200, "RB3261130-01");
            Cart("CT-0211", "2611300-14", Curry2, "S121-40", "06:31:40", 1080, "RB4261130-01");
            Cart("CT-0214", "2611300-15", Curry2, "S121-40", "06:40:12", 1080, "RB4261130-01");
            Cart("CT-0233", "2611300-09", Porridge, "S118-50", "05:12:30", 1200, "RB3261129-02");
        }

        private const string Curry1 = "즉석 카레 순한맛 200g";
        private const string Curry2 = "즉석 카레 매운맛 300g";
        private const string Porridge = "즉석 소고기죽 250g";

        private void Cart(string cart, string lot, string product, string code, string fillEnd, int qty, string used)
        {
            TimeSpan t = TimeSpan.Parse(fillEnd);
            _carts[cart] = new CartInfo { Cart = cart, Lot = lot, ProductName = product, SterCode = code, FillEnd = SampleNow.Date + t, Qty = qty, UsedBatch = used };
        }

        // ---- 살균기 4대 ----

        private RetortState Idle(int n)
        {
            return new RetortState { Number = n, Stage = RetortStage.Idle, Carts = new string[0], TempSeries = new double[0], F0Series = new double[0], XLabels = new string[0] };
        }

        private RetortState Holding2()
        {
            // 유지 18:20 경과, 온도 PV 1 = 살균 온도(같으면 정상)
            return Running(2, "RB2261130-02", Curry1, "S121-30", new[] { "CT-0301", "CT-0305" }, 14 * 60 + 18 * 60 + 20, 18 * 60 + 20, 121.1, 2.05, 0, false);
        }

        private RetortState Holding3()
        {
            // 죽: 온도 PV 1 117.6 < 살균 온도 118.0, 편차 누적 42초
            return Running(3, "RB3261130-01", Porridge, "S118-50", new[] { "CT-0288", "CT-0291", "CT-0297" }, 14 * 60 + 22 * 60 + 5, 22 * 60 + 5, 117.6, 1.85, 42, false);
        }

        private RetortState Running(int n, string batchNo, string product, string code, string[] carts, int elapsedSec, int holdSec, double pv1, double pressure, int deviation, bool fault)
        {
            SterCondition c = _conditions[code];
            int minutes = elapsedSec / 60;
            double[] temp, f0;
            SampleTrend.Build(c.Temp, minutes, SampleTrend.RampMinutes + c.HoldMinutes, null, out temp, out f0);
            DateTime start = SampleNow.AddSeconds(-elapsedSec);
            return new RetortState
            {
                Number = n, Stage = RetortStage.Holding, BatchNo = batchNo, ProductName = product, SterCode = code, Carts = carts,
                Qty = carts.Sum(x => LookupCart(x).Qty), StartTime = start, Pv1 = pv1, Pv2 = temp[minutes], Pressure = pressure,
                HoldElapsedSec = holdSec, Fault = fault, DeviationSec = deviation, F0 = f0[minutes],
                TempSeries = temp, F0Series = f0, XLabels = SampleTrend.Labels(start, minutes),
            };
        }

        private RetortState Done4()
        {
            BatchRecord b = Done4Record();
            return new RetortState
            {
                Number = 4, Stage = RetortStage.Done, BatchNo = b.BatchNo, ProductName = b.ProductName, SterCode = b.SterCode,
                Carts = new[] { "CT-0211", "CT-0214" }, Qty = b.Qty, StartTime = b.Start, Pv1 = 41.8, Pv2 = b.TempSeries[b.TempSeries.Length - 1],
                Pressure = 1.20, HoldElapsedSec = 40 * 60, DeviationSec = b.DeviationSec, F0 = b.FinalF0,
                TempSeries = b.TempSeries, F0Series = b.F0Series, XLabels = b.XLabels,
            };
        }

        private BatchRecord Done4Record()
        {
            // 편차 2건 (11초 + 7초 = 18초), 최종 F0 9.1 (목표 10.0 미만 · 최소 8.0 이상 → 주의), 아직 QA 미판정
            DateTime start = SampleNow.AddMinutes(-(SampleTrend.RampMinutes + 40 + SampleTrend.CoolMinutes + 8));
            return MakeRecord("RB4261130-01", 4, Curry2, "S121-40", 2, 2160, start, 9.1, 18, false, "", null, null, new[] { 11, 7 });
        }

        // ---- 기록 ----

        private BatchRecord MakeRecord(string no, int retort, string product, string code, int carts, int qty, DateTime start,
            double f0, int deviationSec, bool fault, string verdict, string qa, DateTime? decided, int[] deviationEvents)
        {
            SterCondition c = _conditions[code];
            int total = SampleTrend.RampMinutes + c.HoldMinutes + SampleTrend.CoolMinutes;
            double[] temp, series;
            SampleTrend.Build(c.Temp, total, SampleTrend.RampMinutes + c.HoldMinutes, f0, out temp, out series);
            var events = new List<RetortEvent>();
            for (int i = 0; i < deviationEvents.Length; i++)
            {
                DateTime at = start.AddMinutes(SampleTrend.RampMinutes + 9 + i * 11).AddSeconds(14 + i * 9);
                events.Add(new RetortEvent { Start = at, End = at.AddSeconds(deviationEvents[i]), Retort = retort, BatchNo = no,
                    Item = "온도 편차 · 최저(℃)", Extreme = Math.Round(c.Temp - 0.3 - ((start.Minute * 7 + i * 3 + deviationSec) % 9) / 10.0, 1), Decimals = 1, IsAlarm = true });
            }
            if (start.Minute % 4 == 1 && !fault)
            {
                // 냉각 단계 압력이 하한(1.0) 아래로 내려간 이벤트(알람만, 보류 사유는 아님)
                DateTime at = start.AddMinutes(total - 9).AddSeconds(start.Minute);
                events.Add(new RetortEvent { Start = at, End = at.AddSeconds(25 + start.Hour), Retort = retort, BatchNo = no, Item = "냉각 압력 · 최저(kgf/cm²)",
                    Extreme = 0.90 + (start.Hour % 7) / 100.0, Decimals = 2, IsAlarm = true });
            }
            if (fault)
            {
                DateTime at = start.AddMinutes(SampleTrend.RampMinutes + 21);
                events.Add(new RetortEvent { Start = at, End = at.AddMinutes(6), Retort = retort, BatchNo = no, Item = "이상 정지 (M100)", Extreme = double.NaN, IsAlarm = true });
            }
            return new BatchRecord
            {
                BatchNo = no, Retort = retort, ProductName = product, SterCode = code, CartCount = carts, Qty = qty, Start = start,
                End = start.AddMinutes(total), FinalF0 = f0, DeviationSec = deviationSec, Fault = fault, Verdict = verdict, Qa = qa,
                DecidedAt = decided, Events = events, TempSeries = temp, F0Series = series, XLabels = SampleTrend.Labels(start, total),
            };
        }

        // 과거 기록: 날짜, 호기, 시작, 조건, 제품, 카트 수, F0, 편차(초), 이상 정지, 판정, 판정 지연(분), QA
        private void AddHistory()
        {
            object[][] rows =
            {
                new object[] { "11-30 01:20", 3, "S121-40", Curry2, 3, 9.7, 0, false, "출고 가능", 29, "EMP-31022" },
                new object[] { "11-30 05:42", 1, "S121-30", Curry1, 3, 8.4, 0, false, "출고 가능", 17, "EMP-31007" },
                new object[] { "11-30 04:15", 2, "S118-50", Porridge, 4, 6.0, 0, false, "출고 가능", 26, "EMP-31022" },
                new object[] { "11-29 22:08", 3, "S121-40", Curry2, 2, 10.0, 0, false, "출고 가능", 12, "EMP-31022" },
                new object[] { "11-29 20:31", 1, "S121-30", Curry1, 4, 6.0, 9, false, "출고 가능", 41, "EMP-31007" },
                new object[] { "11-29 18:47", 4, "S118-50", Porridge, 3, 7.2, 0, false, "출고 가능", 9, "EMP-31007" },
                new object[] { "11-29 16:20", 2, "S121-40", Curry2, 3, 9.3, 60, false, "보류", 22, "EMP-31022" },
                new object[] { "11-29 14:05", 3, "S121-30", Curry1, 2, 8.9, 0, false, "출고 가능", 15, "EMP-31007" },
                new object[] { "11-29 11:42", 1, "S118-50", Porridge, 4, 5.6, 14, false, "출고 가능", 33, "EMP-31022" },
                new object[] { "11-29 09:10", 4, "S121-30", Curry1, 3, 8.1, 0, false, "출고 가능", 19, "EMP-31007" },
                new object[] { "11-29 06:25", 2, "S121-30", Curry1, 4, 5.4, 0, false, "폐기", 28, "EMP-31022" },
                new object[] { "11-28 21:50", 3, "S121-40", Curry2, 2, 10.6, 0, false, "출고 가능", 11, "EMP-31007" },
                new object[] { "11-28 19:13", 4, "S118-50", Porridge, 3, 3.2, 0, true, "폐기", 35, "EMP-31022" },
                new object[] { "11-28 16:44", 1, "S121-30", Curry1, 3, 8.8, 0, false, "출고 가능", 14, "EMP-31007" },
                new object[] { "11-28 13:02", 2, "S121-40", Curry2, 4, 8.0, 5, false, "출고 가능", 47, "EMP-31022" },
                new object[] { "11-28 10:36", 3, "S118-50", Porridge, 2, 6.4, 0, false, "출고 가능", 18, "EMP-31007" },
                new object[] { "11-28 07:55", 4, "S121-30", Curry1, 3, 9.0, 0, false, "출고 가능", 23, "EMP-31007" },
                new object[] { "11-27 20:18", 1, "S121-40", Curry2, 2, 7.6, 0, false, "보류", 31, "EMP-31022" },
                new object[] { "11-27 17:40", 2, "S121-30", Curry1, 4, 8.3, 0, false, "출고 가능", 16, "EMP-31007" },
                new object[] { "11-27 14:27", 3, "S118-50", Porridge, 3, 6.8, 21, false, "출고 가능", 38, "EMP-31022" },
                new object[] { "11-27 11:09", 4, "S121-40", Curry2, 3, 10.2, 0, false, "출고 가능", 13, "EMP-31007" },
                new object[] { "11-27 08:52", 1, "S118-50", Porridge, 4, 6.2, 11, false, "출고 가능", 21, "EMP-31007" },
                new object[] { "11-27 05:30", 2, "S121-30", Curry1, 3, 8.6, 0, false, "출고 가능", 25, "EMP-31022" },
                new object[] { "11-27 02:48", 4, "S121-40", Curry2, 2, 8.7, 0, false, "출고 가능", 34, "EMP-31022" },
            };
            var serial = new Dictionary<string, int>();
            foreach (object[] r in rows.Reverse())
            {
                DateTime start = new DateTime(2026, int.Parse(((string)r[0]).Substring(0, 2)), int.Parse(((string)r[0]).Substring(3, 2)),
                    int.Parse(((string)r[0]).Substring(6, 2)), int.Parse(((string)r[0]).Substring(9, 2)), 0);
                int n = (int)r[1];
                string key = n + start.ToString("yyMMdd");
                int seq;
                serial[key] = seq = serial.ContainsKey(key) ? serial[key] + 1 : 1;
                SterCondition c = _conditions[(string)r[2]];
                int end = SampleTrend.RampMinutes + c.HoldMinutes + SampleTrend.CoolMinutes;
                int dev = (int)r[6];
                int[] events = dev == 0 ? new int[0] : dev >= 20 ? new[] { dev * 3 / 5, dev - dev * 3 / 5 } : new[] { dev };
                int carts = (int)r[4];
                string no = "RB" + key + "-" + seq.ToString("00");
                _batches.Add(MakeRecord(no, n, (string)r[3], (string)r[2], carts, carts * (c.Code == "S121-40" ? 1080 : c.Code == "S118-50" ? 1200 : 1440),
                    start, (double)r[5], dev, (bool)r[7], (string)r[8], (string)r[10], start.AddMinutes(end + (int)r[9]), events));
            }
        }
    }
}
