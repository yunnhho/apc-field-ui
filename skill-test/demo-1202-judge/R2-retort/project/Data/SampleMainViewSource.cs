using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 지금 = 2026-11-30 14:28:25.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 14, 28, 25);

        private static readonly SterCondition[] Conditions =
        {
            new SterCondition("S121-30", 121.1, 30, 8.0, 6.0),
            new SterCondition("S121-40", 121.1, 40, 10.0, 8.0),
            new SterCondition("S118-50", 118.0, 50, 6.0, 5.0),
        };

        private static readonly string[] ProductCodes = { "FC-CRY-200", "FC-CRY-300", "FC-POR-280" };
        private static readonly string[] ProductNames = { "즉석 카레 순한맛 200g", "즉석 카레 매운맛 300g", "즉석 전복죽 280g" };

        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();
        private readonly List<BatchRecord> _history = new List<BatchRecord>();

        public SampleMainViewSource()
        {
            // 투입 대기 카트(4호기에 넣을 수 있는 것) — 같은 제품 2대, 다른 제품 1대, 90분 초과 1대, 이미 살균된 1대
            AddCart("CT-0312", "2611302-07", 0, new DateTime(2026, 11, 30, 13, 35, 10), 480, null);
            AddCart("CT-0313", "2611302-07", 0, new DateTime(2026, 11, 30, 13, 50, 42), 480, null);
            AddCart("CT-0420", "2611303-02", 1, new DateTime(2026, 11, 30, 14, 2, 5), 360, null);
            AddCart("CT-0455", "2611301-11", 0, new DateTime(2026, 11, 30, 12, 40, 30), 480, null);
            AddCart("CT-0201", "2611302-03", 0, new DateTime(2026, 11, 30, 7, 20, 0), 480, "RB1261130-01");
            // 진행 중 배치의 카트
            AddCart("CT-0301", "2611302-04", 0, new DateTime(2026, 11, 30, 13, 5, 0), 480, "RB1261130-03");
            AddCart("CT-0302", "2611302-04", 0, new DateTime(2026, 11, 30, 13, 12, 0), 480, "RB1261130-03");
            AddCart("CT-0303", "2611302-05", 0, new DateTime(2026, 11, 30, 13, 18, 0), 480, "RB1261130-03");
            AddCart("CT-0304", "2611302-05", 0, new DateTime(2026, 11, 30, 13, 22, 0), 480, "RB1261130-03");
            AddCart("CT-0371", "2611301-08", 2, new DateTime(2026, 11, 30, 13, 20, 0), 520, "RB2261130-02");
            AddCart("CT-0372", "2611301-08", 2, new DateTime(2026, 11, 30, 13, 28, 0), 520, "RB2261130-02");
            AddCart("CT-0373", "2611301-09", 2, new DateTime(2026, 11, 30, 13, 36, 0), 520, "RB2261130-02");
            AddCart("CT-0421", "2611303-01", 1, new DateTime(2026, 11, 30, 12, 10, 0), 360, "RB3261130-02");
            AddCart("CT-0422", "2611303-01", 1, new DateTime(2026, 11, 30, 12, 15, 0), 360, "RB3261130-02");
            AddCart("CT-0423", "2611303-02", 1, new DateTime(2026, 11, 30, 12, 22, 0), 360, "RB3261130-02");
            AddCart("CT-0424", "2611303-02", 1, new DateTime(2026, 11, 30, 12, 30, 0), 360, "RB3261130-02");

            BuildHistory();
        }

        public DateTime Now { get { return SampleNow; } }

        public RetortState[] GetRetorts()
        {
            return new[]
            {
                new RetortState(1, Stage.Hold, false, "RB1261130-03", Conditions[0], ProductNames[0], 4, 121.1, 120.8, 2.10, 442, 6.8, 0, Trend(36, 121.2, 14, 99, 120.8)),
                new RetortState(2, Stage.Hold, false, "RB2261130-02", Conditions[2], ProductNames[2], 3, 117.6, 117.9, 1.85, 1125, 4.1, 42, Trend(45, 118.2, 15, 99, 117.9)),
                new RetortState(3, Stage.Cooling, false, "RB3261130-02", Conditions[1], ProductNames[1], 4, 96.4, 101.2, 0.82, 2400, 10.3, 0, Trend(70, 121.4, 20, 50, 101.2)),
                new RetortState(4, Stage.Idle, false, null, null, null, 0, 24.1, 24.0, 0.00, 0, 0, 0, new double[0]),
            };
        }

        public CartInfo FindCart(string cartBarcode)
        {
            CartInfo c;
            return _carts.TryGetValue(cartBarcode, out c) ? c : null;
        }

        public CartInfo[] GetBatchCarts(string batchNo)
        {
            var list = new List<CartInfo>();
            foreach (var c in _carts.Values) if (c.UsedBatchNo == batchNo) list.Add(c);
            list.Sort((a, b) => string.CompareOrdinal(a.Cart, b.Cart));
            return list.ToArray();
        }

        public string StartBatch(int retortNo, CartInfo[] carts)
        {
            return "RB" + retortNo + SampleNow.ToString("yyMMdd") + "-" + (retortNo == 4 ? "02" : "01");   // 실제는 프로그램이 순번 발번
        }

        public SterCondition GetCondition(string code)
        {
            foreach (var c in Conditions) if (c.Code == code) return c;
            return null;
        }

        public BatchEvent[] GetRecentEvents(int max)
        {
            var all = new List<BatchEvent>();
            foreach (var b in _history) all.AddRange(b.Events);
            all.AddRange(CurrentEvents());
            all.RemoveAll(e => e.Start.Date != SampleNow.Date);   // 오늘 것만(같은 날 이력은 HH:mm:ss)
            all.Sort((a, b) => b.Start.CompareTo(a.Start));
            if (all.Count > max) all.RemoveRange(max, all.Count - max);
            return all.ToArray();
        }

        public BatchRecord GetBatch(string batchNo)
        {
            foreach (var b in _history) if (b.BatchNo == batchNo) return b;
            return null;
        }

        public BatchRecord[] SearchBatches(DateTime from, DateTime to, int retortNo, string product, string decision)
        {
            var list = new List<BatchRecord>();
            foreach (var b in _history)
            {
                if (b.Start.Date < from.Date || b.Start.Date > to.Date) continue;
                if (retortNo != 0 && b.RetortNo != retortNo) continue;
                if (product != null && b.ProductName != product) continue;
                if (decision != null && b.Decision != decision) continue;
                list.Add(b);
            }
            list.Sort((a, b) => b.Start.CompareTo(a.Start));
            return list.ToArray();
        }

        public string[] GetProducts() { return (string[])ProductNames.Clone(); }

        public string FindQaName(string badge) { return badge == "EMP-31007" ? "정수민" : badge == "EMP-31022" ? "박지후" : null; }

        public void SendJudgement(QaResult result) { /* 실제: ERP ZFD_STER_RESULT_S 호출 */ }

        // ---- 샘플 만들기 -------------------------------------------------------------------------------------------------

        private void AddCart(string cart, string lot, int prod, DateTime fillEnd, int qty, string usedBatch)
        {
            _carts[cart] = new CartInfo(cart, lot, ProductCodes[prod], ProductNames[prod], fillEnd, qty, Conditions[prod].Code, usedBatch);
        }

        private static BatchEvent[] CurrentEvents()
        {
            return new[]
            {
                new BatchEvent(StatusKind.Alarm, new DateTime(2026, 11, 30, 14, 26, 41), null, 3, "RB3261130-02", "냉각 압력 저하", "최저 0.82 kgf/cm²"),
                new BatchEvent(StatusKind.Warn, new DateTime(2026, 11, 30, 14, 28, 10), null, 2, "RB2261130-02", "온도 편차", "최저 117.6 ℃"),
                new BatchEvent(StatusKind.Warn, new DateTime(2026, 11, 30, 14, 21, 45), new DateTime(2026, 11, 30, 14, 22, 12), 2, "RB2261130-02", "온도 편차", "최저 117.8 ℃"),
            };
        }

        private static BatchEvent Ev(StatusKind kind, string start, string end, int retort, string batch, string item, string value)
        {
            var s = DateTime.Parse(start);
            return new BatchEvent(kind, s, end == null ? (DateTime?)null : DateTime.Parse(end), retort, batch, item, value);
        }

        private void Rec(string no, int retort, int prod, string start, double f0, int dev, string decision, string qa, string judged, params BatchEvent[] ev)
        {
            var cond = Conditions[prod];
            int carts = (no[no.Length - 1] & 1) == 0 ? 4 : 3;
            if (no == "RB4261130-01") carts = 3;
            var s = DateTime.Parse(start);
            var end = s.AddMinutes(cond.HoldMinutes + 38 + dev % 7);
            _history.Add(new BatchRecord(no, retort, ProductNames[prod], cond, carts, carts * (prod == 1 ? 360 : prod == 2 ? 520 : 480), s, end,
                f0, dev, decision, qa, judged == null ? (DateTime?)null : DateTime.Parse(judged), ev,
                Trend(60, cond.Temperature + 0.3, 12, 36, 38.0), Trend(60, 0, 0, 0, f0, true)));
        }

        private void BuildHistory()
        {
            Rec("RB4261130-02", 4, 1, "2026-11-30 11:40", 10.0, 0, "미판정", null, null);
            Rec("RB1261130-02", 1, 0, "2026-11-30 10:05", 6.0, 21, "미판정", null, null,
                Ev(StatusKind.Warn, "2026-11-30 10:12:30", "2026-11-30 10:12:40", 1, "RB1261130-02", "온도 편차", "최저 120.9 ℃"),
                Ev(StatusKind.Warn, "2026-11-30 10:41:05", "2026-11-30 10:41:16", 1, "RB1261130-02", "온도 편차", "최저 120.8 ℃"));
            Rec("RB3261130-01", 3, 1, "2026-11-30 08:45", 10.6, 0, "출고 가능", "정수민", "2026-11-30 11:55",
                Ev(StatusKind.Alarm, "2026-11-30 09:44:03", "2026-11-30 09:44:51", 3, "RB3261130-01", "냉각 압력 저하", "최저 0.94 kgf/cm²"),
                Ev(StatusKind.Alarm, "2026-11-30 09:51:10", "2026-11-30 09:51:35", 3, "RB3261130-01", "냉각 압력 저하", "최저 0.97 kgf/cm²"));
            Rec("RB2261130-01", 2, 2, "2026-11-30 08:20", 6.4, 75, "미판정", null, null,
                Ev(StatusKind.Warn, "2026-11-30 08:51:20", "2026-11-30 08:52:35", 2, "RB2261130-01", "온도 편차", "최저 117.4 ℃"));
            Rec("RB1261130-01", 1, 0, "2026-11-30 08:05", 8.4, 22, "출고 가능", "정수민", "2026-11-30 10:50",
                Ev(StatusKind.Warn, "2026-11-30 08:20:07", "2026-11-30 08:20:29", 1, "RB1261130-01", "온도 편차", "최저 120.7 ℃"));
            Rec("RB4261130-01", 4, 0, "2026-11-30 07:10", 3.2, 0, "보류", "박지후", "2026-11-30 11:42",
                Ev(StatusKind.Alarm, "2026-11-30 07:32:12", "2026-11-30 07:36:48", 4, "RB4261130-01", "이상 정지", ""));
            Rec("RB3261129-03", 3, 1, "2026-11-29 15:30", 11.2, 0, "출고 가능", "정수민", "2026-11-29 17:48");
            Rec("RB2261129-03", 2, 2, "2026-11-29 14:50", 7.1, 12, "출고 가능", "박지후", "2026-11-29 17:20");
            Rec("RB1261129-04", 1, 0, "2026-11-29 14:05", 8.0, 0, "출고 가능", "정수민", "2026-11-29 16:31");
            Rec("RB4261129-03", 4, 0, "2026-11-29 12:45", 5.7, 64, "폐기", "박지후", "2026-11-29 15:02",
                Ev(StatusKind.Warn, "2026-11-29 13:08:40", "2026-11-29 13:09:44", 4, "RB4261129-03", "온도 편차", "최저 120.6 ℃"));
            Rec("RB3261129-02", 3, 1, "2026-11-29 11:20", 9.3, 0, "출고 가능", "정수민", "2026-11-29 14:05");
            Rec("RB2261129-02", 2, 2, "2026-11-29 10:40", 6.0, 0, "출고 가능", "정수민", "2026-11-29 13:12");
            Rec("RB1261129-03", 1, 0, "2026-11-29 09:35", 8.8, 0, "출고 가능", "박지후", "2026-11-29 12:20");
            Rec("RB4261129-02", 4, 1, "2026-11-29 08:50", 10.4, 8, "출고 가능", "정수민", "2026-11-29 11:44");
            Rec("RB3261129-01", 3, 2, "2026-11-29 07:55", 6.8, 0, "출고 가능", "박지후", "2026-11-29 10:30");
            Rec("RB2261129-01", 2, 0, "2026-11-29 07:15", 8.2, 0, "출고 가능", "정수민", "2026-11-29 10:02");
            Rec("RB1261128-03", 1, 1, "2026-11-28 14:10", 10.2, 0, "출고 가능", "박지후", "2026-11-28 17:03");
            Rec("RB3261128-03", 3, 2, "2026-11-28 13:25", 5.0, 33, "출고 가능", "박지후", "2026-11-28 16:10");
            Rec("RB2261128-03", 2, 0, "2026-11-28 12:40", 8.6, 0, "출고 가능", "정수민", "2026-11-28 15:12");
            Rec("RB4261128-02", 4, 1, "2026-11-28 11:50", 7.4, 18, "보류", "정수민", "2026-11-28 14:25");
            Rec("RB1261128-02", 1, 0, "2026-11-28 10:55", 9.1, 0, "출고 가능", "박지후", "2026-11-28 13:38");
            Rec("RB3261128-02", 3, 2, "2026-11-28 10:05", 6.3, 0, "출고 가능", "정수민", "2026-11-28 12:50");
            Rec("RB2261128-02", 2, 1, "2026-11-28 09:15", 10.1, 5, "출고 가능", "박지후", "2026-11-28 12:01");
            Rec("RB4261128-01", 4, 0, "2026-11-28 08:20", 8.0, 0, "출고 가능", "정수민", "2026-11-28 11:05");
            Rec("RB1261128-01", 1, 2, "2026-11-28 07:30", 6.6, 0, "출고 가능", "박지후", "2026-11-28 10:14");
        }

        /// <summary>시간순 온도 곡선(승온→유지→냉각). f0 모드(cumulative)면 최종값이 last인 누적 F0 곡선.</summary>
        private static double[] Trend(int n, double peak, int h1, int h2, double last, bool cumulative = false)
        {
            var v = new double[n];
            if (cumulative)
            {
                for (int i = 0; i < n; i++) v[i] = last * Math.Pow((double)i / (n - 1), 2.2);
                return v;
            }
            for (int i = 0; i < n; i++)
            {
                if (i < h1) v[i] = 30 + (peak - 30) * i / h1;
                else if (i < h2) v[i] = peak - 0.25 * Math.Abs(Math.Sin(i * 1.7));
                else v[i] = peak - (peak - last) * (i - h2 + 1) / (double)(n - h2);
            }
            v[n - 1] = last;
            return v;
        }
    }
}
