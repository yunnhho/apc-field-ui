using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace RetortBatchRecorder.Data
{
    /// <summary>화면 확인·render용 샘플 데이터(기준 시각 2026-12-01 14:30:00). 실제 연결 때 IMainViewSource를 새로 구현한다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int TrendPoints = 30;
        private const double WindowStartShare = 0.15;   // 추이 창 시작 시점에 이미 쌓인 F0 비율
        private static readonly DateTime SampleNow = new DateTime(2026, 12, 1, 14, 30, 0);
        private static readonly string[] QaBadges = { "EMP-20417", "EMP-20533" };
        private static readonly string[] QaNames = { "박서연", "김도현", "이정민" };

        private readonly List<RetortState> _retorts = new List<RetortState>();
        private readonly Dictionary<string, CartInfo> _carts = new Dictionary<string, CartInfo>();
        private readonly List<string> _judged = new List<string>();
        private int _batchSeq = 2;

        public SampleMainViewSource()
        {
            AddCart("CT-0431", "2612011-03", "S121-30", 13, 48, false);
            AddCart("CT-0432", "2612011-04", "S121-30", 14, 2, false);
            AddCart("CT-0433", "2612012-01", "S121-40", 14, 10, false);
            AddCart("CT-0434", "2612011-05", "S121-30", 12, 50, false);   // 100분 경과 → 거부
            AddCart("CT-0435", "2612011-01", "S121-30", 11, 5, true);     // 이미 살균 → 거부
            AddCart("CT-0436", "2612012-02", "S121-30", 13, 0, false);    // 정확히 90분 → 허용
            AddCart("CT-0421", "2612011-02", "S121-30", 13, 10, true);
            AddCart("CT-0422", "2612011-02", "S121-30", 13, 12, true);

            double[] t1 = Trend(TrendPoints, 10, 120.4, 20, 120.4);
            double[] t2 = Trend(TrendPoints, 8, 121.0, 14, 104.8);
            double[] t4 = Trend(TrendPoints, 6, 118.0, 12, 44.1);
            _retorts.Add(new RetortState(1, Stage.Holding, "RB1261201-02", "S121-30", new[] { "CT-0421", "CT-0422" },
                121.1, 120.4, 2.05, 6.4, 18 * 60 + 42, 0, false, false, t1, F0Curve(t1, 6.4)));
            _retorts.Add(new RetortState(2, Stage.Cooling, "RB2261201-01", "S121-40", new[] { "CT-0410", "CT-0411", "CT-0412" },
                96.3, 104.8, 0.82, 10.6, 40 * 60, 0, false, false, t2, F0Curve(t2, 10.6)));
            _retorts.Add(new RetortState(3, Stage.Idle, "", "", new string[0],
                double.NaN, double.NaN, double.NaN, double.NaN, 0, 0, false, false, new double[0], new double[0]));
            _retorts.Add(new RetortState(4, Stage.Done, "RB4261201-01", "S118-50", new[] { "CT-0401", "CT-0402", "CT-0403", "CT-0404" },
                42.3, 44.1, 1.02, 5.6, 50 * 60, 18, false, false, t4, F0Curve(t4, 5.6)));
        }

        public DateTime Now { get { return SampleNow; } }

        public IList<RetortState> GetRetorts() { return _retorts.ToArray(); }

        public IList<EventRow> GetEvents()
        {
            return new[]
            {
                Ev(14, 27, 12, 2, StatusKind.Alarm, "냉각 압력 하한 미달 0.82 (하한 1.00)"),
                Ev(14, 11, 18, 1, StatusKind.Info, "유지 시작 · RB1261201-02"),
                Ev(14, 8, 45, 4, StatusKind.Warn, "배치 완료 · F0 5.6 (목표 6.0)"),
                Ev(13, 52, 10, 3, StatusKind.Info, "이상 정지 복구 · 대기"),
                Ev(13, 51, 29, 2, StatusKind.Info, "온도 편차 해소 · PV 1 121.1"),
                Ev(13, 51, 6, 2, StatusKind.Alarm, "온도 편차 PV 1 120.8 (살균 121.1)"),
                Ev(13, 46, 20, 1, StatusKind.Info, "배치 시작 · RB1261201-02"),
                Ev(13, 41, 26, 3, StatusKind.Alarm, "이상 정지 · 도어 인터락"),
                Ev(13, 5, 40, 4, StatusKind.Info, "온도 편차 해소 · PV 1 118.0"),
                Ev(13, 5, 22, 4, StatusKind.Alarm, "온도 편차 PV 1 117.6 (살균 118.0)"),
                Ev(12, 21, 10, 4, StatusKind.Info, "배치 시작 · RB4261201-01"),
            };
        }

        public IList<string> GetPendingCartCodes() { return new[] { "CT-0431", "CT-0432" }; }

        public CartInfo FindCart(string code)
        {
            CartInfo c;
            return _carts.TryGetValue(code, out c) ? c : null;
        }

        public string StartBatch(int retortNo, IList<string> cartCodes)
        {
            var cond = BatchRules.Find(FindCart(cartCodes[0]).ConditionCode);
            string batchNo = "RB" + retortNo + SampleNow.ToString("yyMMdd") + "-" + (++_batchSeq).ToString("00");
            double[] none = new double[0];
            var copy = new string[cartCodes.Count];
            cartCodes.CopyTo(copy, 0);
            for (int i = 0; i < _retorts.Count; i++)
                if (_retorts[i].No == retortNo)
                    _retorts[i] = new RetortState(retortNo, Stage.Heating, batchNo, cond.Code, copy,
                        35.0, 33.2, 1.80, 0.0, 0, 0, false, false, none, none);
            return batchNo;
        }

        public QaBatch GetQaBatch(string batchNo)
        {
            foreach (var r in _retorts)
            {
                if (r.BatchNo != batchNo) continue;
                var cond = BatchRules.Find(r.ConditionCode);
                var events = new List<EventRow>();
                var all = GetEvents();
                for (int i = all.Count - 1; i >= 0; i--) if (all[i].RetortNo == r.No) events.Add(all[i]);   // 시간순
                return new QaBatch(r.BatchNo, r.No, cond, r.Carts.Length, r.F0, r.LowSec, BatchRules.Final(r.F0, cond, r.LowSec, r.Stopped), events);
            }
            throw new ArgumentException("알 수 없는 배치 번호: " + batchNo);
        }

        public bool IsQa(string badge) { return Array.IndexOf(QaBadges, badge) >= 0; }

        public void SaveJudgement(string batchNo, string decision, string remark, string badge)
        {
            _judged.Add(batchNo);   // 실제로는 DB에 저장
            for (int i = 0; i < _retorts.Count; i++)
            {
                var r = _retorts[i];
                if (r.BatchNo == batchNo)
                    _retorts[i] = new RetortState(r.No, r.Stage, r.BatchNo, r.ConditionCode, r.Carts, r.Pv1, r.Pv2, r.Pressure, r.F0,
                        r.HoldElapsedSec, r.LowSec, r.Stopped, true, r.Pv2Trend, r.F0Trend);
            }
        }

        public IList<HistoryRow> QueryHistory(DateTime from, DateTime to, int retortNo, string product, string decision)
        {
            var rows = new List<HistoryRow>();
            var conds = BatchRules.Conditions;
            for (var d = to.Date; d >= from.Date && (to.Date - d).Days < 60; d = d.AddDays(-1))
            {
                for (int slot = 2; slot >= 0; slot--)
                {
                    int seed = d.DayOfYear * 3 + slot;
                    var cond = conds[seed % 3];
                    int retort = (d.Day + slot) % 4 + 1;
                    var start = d.AddHours(6 + slot * 4).AddMinutes(seed * 7 % 50);
                    var end = start.AddMinutes(cond.HoldMin + 40 + seed * 3 % 9);
                    if (end > SampleNow) continue;
                    if (retortNo != 0 && retort != retortNo) continue;
                    if (!string.IsNullOrEmpty(product) && cond.Product != product) continue;

                    double f0 = Math.Round(cond.TargetF0 + (seed * 13 % 19 - 4) * 0.25, 1);
                    if (seed % 11 == 0) f0 = Math.Round(cond.MinF0 - 0.4, 1);   // 자동 보류
                    if (seed % 13 == 5) f0 = cond.MinF0;                         // 최소 F0와 같음 → 주의
                    int lowSec = seed * 7 % 5 == 0 ? seed * 3 % 40 : 0;
                    if (seed % 17 == 3) lowSec = 74;                             // 자동 보류
                    var auto = BatchRules.Final(f0, cond, lowSec, false);
                    string dec = Decide(auto, seed);
                    if (!string.IsNullOrEmpty(decision) && dec != decision) continue;

                    DateTime? judgedAt = dec.Length == 0 ? (DateTime?)null : end.AddMinutes(20 + seed * 5 % 60);
                    rows.Add(new HistoryRow("RB" + retort + d.ToString("yyMMdd") + "-" + (slot + 1).ToString("00"), retort, cond,
                        1 + seed * 5 % 4, start, end, f0, lowSec, auto, dec, dec.Length == 0 ? "" : QaNames[seed % 3], judgedAt));
                }
            }
            return rows;
        }

        private static string Decide(Verdict auto, int seed)
        {
            if (seed % 9 == 4) return "";   // 판정 전
            if (auto.Kind == StatusKind.Run) return "출고 가능";
            if (auto.Kind == StatusKind.Warn) return seed % 2 == 0 ? "출고 가능" : "보류";
            return seed % 3 == 0 ? "폐기" : "보류";
        }

        private void AddCart(string code, string lot, string cond, int h, int m, bool sterilized)
        {
            _carts[code] = new CartInfo(code, lot, cond, new DateTime(2026, 12, 1, h, m, 0), sterilized);
        }

        private static EventRow Ev(int h, int m, int s, int retort, StatusKind kind, string text)
        {
            return new EventRow(new DateTime(2026, 12, 1, h, m, s), retort, kind, text);
        }

        /// <summary>승온 → 유지 → 냉각 PV 2 곡선 샘플. 마지막 점 = endTemp.</summary>
        private static double[] Trend(int n, int heatN, double holdTemp, int holdN, double endTemp)
        {
            var v = new double[n];
            int coolN = n - heatN - holdN;
            for (int i = 0; i < n; i++)
            {
                if (i < heatN) v[i] = 30.0 + (holdTemp - 30.0) * i / heatN;
                else if (i < heatN + holdN) v[i] = holdTemp + ((i * 7 % 5) - 2) * 0.05;
                else v[i] = holdTemp + (endTemp - holdTemp) * (i - heatN - holdN + 1) / (double)coolN;
            }
            v[n - 1] = endTemp;
            return v;
        }

        /// <summary>온도 곡선의 F0 누적. 마지막 점 = finalF0가 되도록 맞춘다.</summary>
        private static double[] F0Curve(double[] temps, double finalF0)
        {
            var cum = new double[temps.Length];
            double sum = 0;
            for (int i = 0; i < temps.Length; i++) { sum += BatchRules.F0Step(temps[i]); cum[i] = sum; }
            // 추이 창은 최근 30분이라 창 시작 시점에 이미 F0가 쌓여 있다(0에서 시작하지 않음 → 세로축이 0부터)
            double before = finalF0 * WindowStartShare;
            for (int i = 0; i < cum.Length; i++) cum[i] = before + cum[i] / sum * (finalF0 - before);
            return cum;
        }
    }
}
