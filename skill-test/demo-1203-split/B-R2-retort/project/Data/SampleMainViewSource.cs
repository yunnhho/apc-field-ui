using System;
using System.Collections.Generic;
using System.Linq;
using RetortBatchRecorder.Logic;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 현재 시각은 2026-11-30 11:05:00 고정.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime SampleNow = new DateTime(2026, 11, 30, 11, 5, 0);
        private const string QaBadgeOk1 = "EMP-31007", QaBadgeOk2 = "EMP-31012";
        private const int RecentEventRows = 17;   // 최근 이벤트 표가 스크롤 없이 보이는 줄 수

        private static readonly SterCondition[] Conditions =
        {
            new SterCondition("S121-30", 121.1, 30, 8.0, 6.0),
            new SterCondition("S121-40", 121.1, 40, 10.0, 8.0),
            new SterCondition("S118-50", 118.0, 50, 6.0, 5.0),
        };

        private static readonly string[] ProductNames =
        {
            "즉석 카레 순한맛 200g", "즉석 카레 매운맛 300g", "즉석 야채죽 250g",
        };

        private readonly List<UnitSnapshot> _units = new List<UnitSnapshot>();
        private readonly List<CartInfo> _carts = new List<CartInfo>();
        private readonly List<CartInfo> _staged = new List<CartInfo>();   // 4호기에 스캔해 둔 카트
        private readonly List<EventRecord> _events = new List<EventRecord>();
        private readonly List<BatchRecord> _batches = new List<BatchRecord>();

        public SampleMainViewSource()
        {
            BuildCarts();
            BuildHistory();
            BuildUnits();
            BuildEvents();
            _staged.Add(FindCart("CT-0312"));
            _staged.Add(FindCart("CT-0318"));
        }

        public DateTime Now { get { return SampleNow; } }
        public IList<UnitSnapshot> GetUnits() { return _units; }
        public SterCondition GetCondition(string code) { return Conditions.FirstOrDefault(c => c.Code == code); }
        public IList<string> GetProductNames() { return ProductNames; }
        public IList<EventRecord> GetRecentEvents() { return _events; }
        public IList<CartInfo> GetStagedCarts(int unit) { return unit == 4 ? new List<CartInfo>(_staged) : new List<CartInfo>(); }
        public CartInfo FindCart(string barcode) { return _carts.FirstOrDefault(c => c.Cart == barcode); }
        public BatchRecord GetBatch(string batchNo) { return _batches.FirstOrDefault(b => b.BatchNo == batchNo); }

        public string StartBatch(int unit, IList<CartInfo> carts)
        {
            // 실제: PLC에 배치 시작 신호 + 배치 번호 발번 저장
            int seq = _batches.Count(b => b.Unit == unit && b.Started.Date == SampleNow.Date) + 1;
            string no = "RB" + unit + SampleNow.ToString("yyMMdd") + "-" + seq.ToString("00");
            UnitSnapshot u = _units[unit - 1];
            u.Stage = Stage.Heating; u.BatchNo = no; u.CartCount = carts.Count;
            u.Qty = carts.Sum(c => c.Qty); u.ProductName = carts[0].ProductName; u.SterCode = carts[0].SterCode;
            u.TempRef = 31.4; u.TempCore = 30.8; u.Pressure = 1.02; u.F0 = 0; u.DeviationSec = 0; u.HoldElapsedSec = 0;
            u.TempTrend = new double[] { 30.8 }; u.F0Trend = new double[] { 0 };
            u.TrendLabels = new[] { SampleNow.ToString("HH:mm"), "", SampleNow.ToString("HH:mm") };
            _staged.Clear();
            return no;
        }

        public IList<BatchRecord> SearchBatches(DateTime from, DateTime to, int unit, string product, string verdictFilter)
        {
            var list = new List<BatchRecord>();
            foreach (BatchRecord b in _batches.OrderByDescending(x => x.Started))
            {
                if (b.Started.Date < from.Date || b.Started.Date > to.Date) continue;
                if (unit != 0 && b.Unit != unit) continue;
                if (product.Length > 0 && b.ProductName != product) continue;
                if (verdictFilter == "미판정" ? b.Verdict.Length != 0 : verdictFilter.Length > 0 && b.Verdict != verdictFilter) continue;
                list.Add(b);
            }
            return list;
        }

        public string CheckQaBadge(string badge)
        {
            if (badge == QaBadgeOk1 || badge == QaBadgeOk2) return null;
            return badge + " · QA 권한이 없는 사원증입니다";
        }

        public string SaveVerdict(string batchNo, string verdict, string remark, string qaBadge, DateTime judgedAt)
        {
            BatchRecord b = GetBatch(batchNo);
            if (b == null) return "배치를 찾을 수 없습니다: " + batchNo;
            // 실제: ERP ZFD_STER_RESULT_S (배치, Lot 목록, F0, 판정, QA 사번, 판정 일시) 전송 후 기록 저장
            b.Verdict = verdict; b.QaBadge = qaBadge; b.JudgedAt = judgedAt;
            return null;
        }

        // ---------------- 샘플 구성 ----------------

        private void BuildCarts()
        {
            DateTime d = SampleNow.Date;
            AddCart("CT-0312", "2611302-07", 0, d.AddHours(9).AddMinutes(58).AddSeconds(10), "");
            AddCart("CT-0318", "2611302-08", 0, d.AddHours(10).AddMinutes(3).AddSeconds(45), "");
            AddCart("CT-0325", "2611302-09", 0, d.AddHours(10).AddMinutes(10).AddSeconds(30), "");
            AddCart("CT-0305", "2611302-05", 0, d.AddHours(9).AddMinutes(35), "");          // 정확히 90분 = 허용
            AddCart("CT-0301", "2611301-11", 0, d.AddHours(9).AddMinutes(20), "");          // 105분 = 거부
            AddCart("CT-0322", "2611303-02", 2, d.AddHours(10).AddMinutes(20), "");         // 살균 조건 다름
            AddCart("CT-0290", "2611302-01", 0, d.AddHours(7).AddMinutes(30), "RB3261130-01");   // 이미 살균됨
        }

        private void AddCart(string cart, string lot, int product, DateTime fillEnd, string used)
        {
            string[] codes = { "FC-CRY-200", "FC-CRY-300", "FC-JUK-250" };
            _carts.Add(new CartInfo(cart, lot, codes[product], ProductNames[product], Conditions[product == 1 ? 1 : product == 2 ? 2 : 0].Code, fillEnd, 1440, used));
        }

        private void BuildUnits()
        {
            DateTime d = SampleNow.Date;
            _units.Add(new UnitSnapshot
            {
                Unit = 1, Stage = Stage.Holding, BatchNo = "RB1261130-02", ProductName = ProductNames[2], SterCode = "S118-50",
                CartCount = 3, Qty = 4320, TempRef = 118.0, TempCore = 117.6, Pressure = 2.15, HoldElapsedSec = 1100, Rpm = 12,
                F0 = 2.1, DeviationSec = 0,
                TempTrend = Temp(46, 20, 118.0, 117.6), F0Trend = F0Curve(46, 2.1), TrendLabels = Labels(d.AddHours(10).AddMinutes(20), SampleNow),
            });
            _units.Add(new UnitSnapshot
            {
                Unit = 2, Stage = Stage.Holding, BatchNo = "RB2261130-02", ProductName = ProductNames[0], SterCode = "S121-30",
                CartCount = 4, Qty = 5760, TempRef = 119.8, TempCore = 119.6, Pressure = 2.31, HoldElapsedSec = 1590, Rpm = 12,
                F0 = 6.9, DeviationSec = 45,
                TempTrend = Temp(54, 26, 121.1, 119.6), F0Trend = F0Curve(54, 6.9), TrendLabels = Labels(d.AddHours(10).AddMinutes(12), SampleNow),
            });
            BatchRecord done = GetBatch("RB3261130-01");
            _units.Add(new UnitSnapshot
            {
                Unit = 3, Stage = Stage.Done, BatchNo = done.BatchNo, ProductName = done.ProductName, SterCode = done.SterCode,
                CartCount = done.CartCount, Qty = done.Qty, TempRef = 38.4, TempCore = 41.2, Pressure = 1.01, HoldElapsedSec = 1800, Rpm = 0,
                F0 = done.FinalF0, DeviationSec = done.DeviationSec,
                TempTrend = done.TempTrend, F0Trend = done.F0Trend, TrendLabels = done.TrendLabels,
            });
            _units.Add(new UnitSnapshot { Unit = 4, Stage = Stage.Standby, BatchNo = "", ProductName = "", SterCode = "", Rpm = 0 });
        }

        private void BuildEvents()
        {
            DateTime d = SampleNow.Date;
            _events.Add(new EventRecord(d.AddHours(11).AddMinutes(4).AddSeconds(38), null, 2, "RB2261130-02", "온도 편차", "최저 119.8 ℃ (기준 121.1)", true));
            _events.Add(new EventRecord(d.AddHours(10).AddMinutes(49).AddSeconds(5), d.AddHours(10).AddMinutes(49).AddSeconds(28), 2, "RB2261130-02", "온도 편차", "최저 120.4 ℃ (기준 121.1)", false));
            foreach (BatchRecord b in _batches) _events.AddRange(b.Events);
            _events.Sort((a, b) => b.Start.CompareTo(a.Start));
            if (_events.Count > RecentEventRows) _events.RemoveRange(RecentEventRows, _events.Count - RecentEventRows);
        }

        private static string[] Labels(DateTime start, DateTime now)
        {
            return new[] { start.ToString("HH:mm"), start.AddMinutes((now - start).TotalMinutes / 2).ToString("HH:mm"), now.ToString("HH:mm") };
        }

        /// <summary>1분 간격 온도 곡선: 승온 → 유지(살균 온도 부근) → 마지막 점 = 현재값.</summary>
        private static double[] Temp(int points, int rampPoints, double ster, double last)
        {
            var v = new double[points];
            for (int i = 0; i < points; i++)
            {
                if (i < rampPoints) v[i] = 25 + (ster - 25) * Math.Sin(Math.PI / 2 * i / rampPoints);
                else v[i] = ster + 0.15 + Math.Sin(i * 1.7) * 0.25;
            }
            v[points - 1] = last;
            return v;
        }

        private static double[] F0Curve(int points, double last)
        {
            var v = new double[points];
            for (int i = 0; i < points; i++) v[i] = Math.Round(last * Math.Pow((double)i / (points - 1), 2.2), 2);
            v[points - 1] = last;
            return v;
        }

        // 배치 기록: 일수 전, 시작 HH:mm, 호기, 조건 번호(0~2), 카트 수, 최종 F0, 편차 초, 이상 정지, 판정, QA
        private static readonly object[][] History =
        {
            new object[] { 0, "07:20", 4, 0, 4, 3.2, 0, true, "폐기", QaBadgeOk2 },
            new object[] { 0, "06:30", 2, 1, 3, 10.4, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 0, "06:10", 1, 2, 4, 6.4, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 0, "08:52", 3, 0, 3, 7.9, 22, false, "", "" },
            new object[] { 1, "13:40", 3, 0, 4, 8.0, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 1, "11:05", 1, 1, 2, 9.1, 41, false, "출고 가능", QaBadgeOk2 },
            new object[] { 1, "09:15", 2, 2, 4, 4.7, 0, false, "보류", QaBadgeOk1 },
            new object[] { 1, "07:00", 4, 0, 4, 8.7, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 2, "14:20", 2, 0, 3, 6.0, 0, false, "출고 가능", QaBadgeOk2 },
            new object[] { 2, "10:30", 1, 0, 4, 9.2, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 2, "08:05", 3, 1, 4, 10.0, 59, false, "출고 가능", QaBadgeOk1 },
            new object[] { 3, "15:10", 4, 2, 3, 6.8, 0, false, "출고 가능", QaBadgeOk2 },
            new object[] { 3, "09:45", 2, 0, 4, 5.4, 63, false, "폐기", QaBadgeOk1 },
            new object[] { 3, "07:25", 1, 1, 4, 11.2, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 4, "12:30", 3, 0, 2, 8.3, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 4, "08:40", 4, 2, 4, 5.0, 0, false, "출고 가능", QaBadgeOk2 },
            new object[] { 5, "13:15", 1, 0, 4, 8.9, 18, false, "출고 가능", QaBadgeOk1 },
            new object[] { 5, "09:00", 2, 1, 3, 7.7, 0, false, "보류", QaBadgeOk2 },
            new object[] { 6, "14:00", 3, 2, 4, 7.1, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 6, "10:20", 4, 0, 4, 8.4, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 7, "11:35", 1, 0, 3, 9.6, 0, false, "출고 가능", QaBadgeOk2 },
            new object[] { 7, "07:50", 2, 1, 4, 10.8, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 8, "13:05", 4, 1, 4, 9.4, 0, false, "출고 가능", QaBadgeOk2 },
            new object[] { 8, "09:30", 3, 0, 3, 7.5, 0, false, "출고 가능", QaBadgeOk1 },
            new object[] { 8, "07:10", 1, 2, 4, 6.2, 27, false, "출고 가능", QaBadgeOk1 },
        };

        private void BuildHistory()
        {
            foreach (object[] h in History)
            {
                DateTime start = SampleNow.Date.AddDays(-(int)h[0]).Add(TimeSpan.Parse((string)h[1]));
                int unit = (int)h[2];
                SterCondition cond = Conditions[(int)h[3]];
                int seq = _batches.Count(b => b.Unit == unit && b.Started.Date == start.Date) + 1;
                int total = 35 + cond.HoldMinutes + 20;
                double f0 = (double)h[5];
                int dev = (int)h[6];
                bool stop = (bool)h[7];
                string no = "RB" + unit + start.ToString("yyMMdd") + "-" + seq.ToString("00");
                var rec = new BatchRecord
                {
                    BatchNo = no, Unit = unit, ProductName = ProductNames[(int)h[3]], SterCode = cond.Code,
                    CartCount = (int)h[4], Qty = (int)h[4] * 1440, Started = start, Finished = start.AddMinutes(total),
                    FinalF0 = f0, MinF0 = cond.MinF0, TargetF0 = cond.TargetF0, DeviationSec = dev, EmergencyStop = stop,
                    Verdict = (string)h[8], QaBadge = (string)h[9],
                    JudgedAt = ((string)h[8]).Length == 0 ? (DateTime?)null : start.AddMinutes(total + 25 + dev % 40),
                    Events = MakeEvents(unit, no, start, cond, dev, stop, _batches.Count % 3 == 1 || ((int)h[0] == 0 && (string)h[1] == "08:52")),
                    TempTrend = Temp(total, 35, cond.Temp, 41.2), F0Trend = F0Curve(total, f0),
                    TrendLabels = Labels(start, start.AddMinutes(total)),
                };
                _batches.Add(rec);
            }
        }

        private static IList<EventRecord> MakeEvents(int unit, string no, DateTime start, SterCondition cond, int dev, bool stop, bool pressure)
        {
            var list = new List<EventRecord>();
            DateTime hold = start.AddMinutes(35);
            if (stop)
                list.Add(new EventRecord(start.AddMinutes(25).AddSeconds(10), start.AddMinutes(32).AddSeconds(30), unit, no, "이상 정지", "M100 ON", true));
            if (dev > 0)
            {
                int first = dev >= 40 ? dev / 2 : dev;
                list.Add(new EventRecord(hold.AddMinutes(13).AddSeconds(41), hold.AddMinutes(13).AddSeconds(41 + first), unit, no, "온도 편차",
                    "최저 " + BatchRules.Temp(cond.Temp - 0.5) + " ℃ (기준 " + BatchRules.Temp(cond.Temp) + ")", false));
                if (dev - first > 0)
                    list.Add(new EventRecord(hold.AddMinutes(21).AddSeconds(8), hold.AddMinutes(21).AddSeconds(8 + dev - first), unit, no, "온도 편차",
                        "최저 " + BatchRules.Temp(cond.Temp - 0.9) + " ℃ (기준 " + BatchRules.Temp(cond.Temp) + ")", false));
            }
            if (pressure)
                list.Add(new EventRecord(hold.AddMinutes(60 - 35 + 6).AddSeconds(12), hold.AddMinutes(60 - 35 + 6).AddSeconds(48), unit, no, "냉각 압력 저하", "최저 0.92 kgf/cm²", true));
            return list;
        }
    }
}
