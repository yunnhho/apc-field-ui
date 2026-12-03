using System;
using System.Collections.Generic;
using System.Linq;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 현재 시각 2026-11-30 14:20:00 기준.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int HeatMinutes = 20, CoolMinutes = 15;
        private const string QaEmployee = "EMP-31007", QaEmployee2 = "EMP-31022";

        private static readonly SterCondition[] Conditions =
        {
            new SterCondition("S121-30", 121.1, 30, 8.0, 6.0),
            new SterCondition("S121-40", 121.1, 40, 10.0, 8.0),
            new SterCondition("S118-50", 118.0, 50, 6.0, 5.0),
        };
        private static readonly string[][] Products =
        {
            new[] { "FC-CRY-200", "즉석 카레 순한맛 200g", "S121-30" },
            new[] { "FC-CRY-300", "즉석 카레 매운맛 300g", "S121-40" },
            new[] { "FC-POR-250", "즉석 죽 참치 250g", "S118-50" },
        };

        private readonly DateTime _now = new DateTime(2026, 11, 30, 14, 20, 0);
        private readonly List<BatchRecord> _records = new List<BatchRecord>();
        private readonly Dictionary<int, MachineState> _started = new Dictionary<int, MachineState>();

        public SampleMainViewSource()
        {
            // 호기, 제품, 카트 수, 시작, F0, 편차(초), 이상 정지, 판정, QA, 판정 일시(분 뒤)
            Add("RB2261130-03", 2, 0, 4, "2026-11-30 13:05", 7.96, 15, false, Judgement.None, null, 0);
            Add("RB1261130-01", 1, 1, 3, "2026-11-30 06:10", 9.4, 74, false, Judgement.None, null, 0);
            Add("RB4261130-01", 4, 2, 2, "2026-11-30 08:55", 5.0, 0, false, Judgement.Release, QaEmployee, 95);
            Add("RB2261130-02", 2, 0, 4, "2026-11-30 07:50", 8.0, 0, false, Judgement.Release, QaEmployee, 80);
            Add("RB3261129-03", 3, 1, 4, "2026-11-29 15:30", 7.4, 0, false, Judgement.Hold, QaEmployee2, 120);
            Add("RB1261129-02", 1, 0, 3, "2026-11-29 13:00", 9.2, 60, false, Judgement.Discard, QaEmployee, 130);
            Add("RB4261129-02", 4, 2, 2, "2026-11-29 10:10", 6.8, 0, false, Judgement.Release, QaEmployee2, 90);
            Add("RB2261129-01", 2, 0, 4, "2026-11-29 08:20", 8.9, 22, false, Judgement.Release, QaEmployee, 100);
            Add("RB3261128-02", 3, 0, 4, "2026-11-28 14:40", 6.0, 0, false, Judgement.Release, QaEmployee, 75);
            Add("RB1261128-01", 1, 1, 3, "2026-11-28 09:30", 10.2, 0, false, Judgement.Release, QaEmployee2, 110);
            Add("RB4261127-01", 4, 2, 2, "2026-11-27 13:50", 6.4, 0, false, Judgement.Release, QaEmployee, 85);
            Add("RB2261127-02", 2, 1, 4, "2026-11-27 09:15", 5.2, 0, true, Judgement.Hold, QaEmployee2, 140);
            Add("RB3261126-01", 3, 0, 4, "2026-11-26 10:15", 8.3, 0, false, Judgement.Release, QaEmployee, 70);
            Add("RB1261125-02", 1, 1, 2, "2026-11-25 15:05", 10.0, 8, false, Judgement.Release, QaEmployee2, 95);
            Add("RB4261126-02", 4, 2, 2, "2026-11-26 14:30", 5.6, 0, false, Judgement.Release, QaEmployee, 105);
            Add("RB2261126-01", 2, 0, 3, "2026-11-26 08:40", 8.6, 12, false, Judgement.Release, QaEmployee2, 90);
            Add("RB1261127-01", 1, 0, 4, "2026-11-27 07:55", 8.4, 0, false, Judgement.Release, QaEmployee, 85);
            Add("RB3261127-01", 3, 2, 2, "2026-11-27 11:20", 6.1, 31, false, Judgement.Release, QaEmployee2, 100);
            Add("RB4261128-01", 4, 2, 2, "2026-11-28 08:10", 7.2, 0, false, Judgement.Release, QaEmployee, 95);
            Add("RB2261128-02", 2, 1, 4, "2026-11-28 12:50", 10.7, 0, false, Judgement.Release, QaEmployee2, 80);
            Add("RB3261129-01", 3, 0, 3, "2026-11-29 07:35", 8.1, 0, false, Judgement.Release, QaEmployee, 70);
        }

        public DateTime Now { get { return _now; } }

        public IList<MachineState> GetMachines()
        {
            var cry = Conditions[0];
            var por = Conditions[2];
            var list = new List<MachineState>
            {
                // 1호기 유지 18:20 경과, 11:40 남음. 편차 없음(PV1 121.1 = 살균 온도 → 정상)
                Running(1, Stage.Hold, cry, "RB1261130-02", Products[0][1], 3, 121.1, 1.62, 700, 0, HeatMinutes + 18, 5.1, "2026-11-30 13:41"),
                Done2(),
                // 3호기 냉각 중 압력 저하 알람
                Running(3, Stage.Cooling, por, "RB3261130-01", Products[2][1], 2, 96.4, 0.85, 0, 0, HeatMinutes + por.HoldMinutes + 6, 6.3, "2026-11-30 12:26"),
            };
            list.Add(_started.ContainsKey(4) ? _started[4]
                : new MachineState(4, Stage.Idle, null, "", "", 0, double.NaN, double.NaN, double.NaN, -1, 0, false, Judgement.None, null));
            return list;
        }

        private MachineState Done2()
        {
            var r = _records[0];
            var series = GetSeries(r);
            return new MachineState(2, Stage.Done, r.Condition, r.BatchNo, r.ProductName, r.Carts, 38.9, series.Temp[series.Temp.Length - 1], 1.35, 0, r.DeviationSec, false, Judgement.None, series);
        }

        private static MachineState Running(int no, Stage stage, SterCondition c, string batchNo, string product, int carts,
            double pv1, double pressure, int holdRemain, int dev, int points, double f0, string start)
        {
            var series = Curve(DateTime.Parse(start), c, points, f0);
            return new MachineState(no, stage, c, batchNo, product, carts, pv1, series.Temp[series.Temp.Length - 1], pressure, holdRemain, dev, false, Judgement.None, series);
        }

        public CartInfo FindCart(string cartCode)
        {
            switch (cartCode)
            {
                case "CT-0312": return new CartInfo(cartCode, "2611302-07", "FC-CRY-200", Products[0][1], 1440, new DateTime(2026, 11, 30, 13, 52, 10), "S121-30", false);
                case "CT-0318": return new CartInfo(cartCode, "2611302-08", "FC-CRY-200", Products[0][1], 1440, new DateTime(2026, 11, 30, 13, 58, 40), "S121-30", false);
                case "CT-0321": return new CartInfo(cartCode, "2611302-09", "FC-CRY-200", Products[0][1], 1320, new DateTime(2026, 11, 30, 14, 10, 0), "S121-30", false);
                case "CT-0405": return new CartInfo(cartCode, "2611303-02", "FC-CRY-300", Products[1][1], 1152, new DateTime(2026, 11, 30, 14, 5, 30), "S121-40", false);
                case "CT-0299": return new CartInfo(cartCode, "2611301-11", "FC-CRY-200", Products[0][1], 1440, new DateTime(2026, 11, 30, 12, 40, 0), "S121-30", false);
                case "CT-0201": return new CartInfo(cartCode, "2611301-03", "FC-CRY-200", Products[0][1], 1440, new DateTime(2026, 11, 30, 11, 30, 0), "S121-30", true);
                default: return null;
            }
        }

        // 스캔해 둔 카트 3대: 둘은 같은 제품, 하나는 다른 제품(시작 막힘 상태를 보이려고)
        public IList<string> GetStagedCartCodes() { return new[] { "CT-0312", "CT-0318", "CT-0405" }; }

        public string StartBatch(int machineNo, IList<string> cartCodes)
        {
            var first = FindCart(cartCodes[0]);
            var c = Conditions.First(x => x.Code == first.SterCode);
            string batchNo = "RB" + machineNo + _now.ToString("yyMMdd") + "-0" + (machineNo == 4 ? 2 : 1);
            var series = Curve(_now, c, 1, 0.0);
            _started[machineNo] = new MachineState(machineNo, Stage.Heating, c, batchNo, first.ProductName, cartCodes.Count, 35.0, 35.0, 1.10, -1, 0, false, Judgement.None, series);
            return batchNo;
        }

        public BatchRecord GetBatchForJudgement(int machineNo)
        {
            return _records.FirstOrDefault(r => r.Machine == machineNo && r.Judged == Judgement.None);
        }

        public bool IsQaEmployee(string empCode) { return empCode == QaEmployee || empCode == QaEmployee2; }

        public bool SaveJudgement(string batchNo, Judgement judgement, string qaEmp, string remark) { return true; }   // 샘플: ERP 전송 없음

        public IList<BatchRecord> QueryBatches(DateTime from, DateTime to, int machineNo, string productCode, Judgement? judgement)
        {
            string productName = productCode == null ? null : Products.First(p => p[0] == productCode)[1];
            return _records.Where(r => r.Start.Date >= from.Date && r.Start.Date <= to.Date
                && (machineNo == 0 || r.Machine == machineNo)
                && (productName == null || r.ProductName == productName)
                && (judgement == null || r.Judged == judgement.Value))
                .OrderByDescending(r => r.Start).ToList();
        }

        public BatchSeries GetSeries(BatchRecord batch)
        {
            int points = HeatMinutes + batch.Condition.HoldMinutes + CoolMinutes + 1;
            return Curve(batch.Start, batch.Condition, points, batch.F0);
        }

        public IList<KeyValuePair<string, string>> GetProducts()
        {
            return Products.Select(p => new KeyValuePair<string, string>(p[0], p[1])).ToList();
        }

        private void Add(string batchNo, int machine, int product, int carts, string start, double f0, int dev, bool fault, Judgement judged, string qa, int judgedAfterMin)
        {
            var c = Conditions[product];
            var s = DateTime.Parse(start);
            var end = s.AddMinutes(HeatMinutes + c.HoldMinutes + CoolMinutes);
            var lots = new List<string>();
            for (int i = 0; i < carts; i++) lots.Add(s.ToString("yyMMdd") + (1 + i % 2) + "-" + (7 + i * 3 + machine).ToString("00"));
            var events = new List<BatchEvent>();
            if (dev > 0) events.Add(new BatchEvent(s.AddMinutes(HeatMinutes + 6), s.AddMinutes(HeatMinutes + 6).AddSeconds(dev), "온도 편차", (c.Temp - 0.7).ToString("0.0") + " ℃ (최저)"));
            if (fault) events.Add(new BatchEvent(s.AddMinutes(HeatMinutes + 12), s.AddMinutes(HeatMinutes + 14), "이상 정지", "M100 ON"));
            _records.Add(new BatchRecord(batchNo, machine, Products[product][1], c, carts, carts * 1440 - (machine % 2) * 96, s, end, f0, dev, fault, judged, qa,
                judged == Judgement.None ? (DateTime?)null : end.AddMinutes(judgedAfterMin), lots, events));
        }

        // 샘플 곡선: 승온 20분 → 유지 → 냉각 15분. 냉점(PV2)은 살균 온도보다 낮게 따라온다. F0는 곡선에서 누적한 뒤 마지막 점이 finalF0가 되게 맞춘다(샘플용).
        private static BatchSeries Curve(DateTime start, SterCondition c, int points, double finalF0)
        {
            var temp = new double[points];
            var f0 = new double[points];
            double hold = c.Temp - 3.0, sum = 0;
            for (int i = 0; i < points; i++)
            {
                double t;
                if (i < HeatMinutes) t = 30 + (hold - 30) * i / HeatMinutes;
                else if (i < HeatMinutes + c.HoldMinutes) t = hold + 0.4 * Math.Sin(i * 1.7);
                else t = Math.Max(38.0, hold - (i - HeatMinutes - c.HoldMinutes) * 5.5);
                temp[i] = Math.Round(t, 1);
                sum += Judge.F0Step(temp[i], 60);
                f0[i] = sum;
            }
            double scale = sum > 0 ? finalF0 / sum : 0;
            for (int i = 0; i < points; i++) f0[i] = Math.Round(f0[i] * scale, 2);
            return new BatchSeries(start, temp, f0);
        }
    }
}
