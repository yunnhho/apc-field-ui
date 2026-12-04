using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>④ OP30 누설 시험: 스캔(OP10·OP20 OK만) → 판정판 + 누설량·시험 압력·재시험 카드 → 최근 시험 목록.</summary>
    internal sealed class LeakView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _leak = Card("누설량", "cc/min");
        private readonly ApcValueCard _pressure = Card("시험 압력", "bar");
        private readonly ApcValueCard _retest = Card("재시험", "/ " + Spec.RetestMax + "회");
        private readonly ApcGrid _grid = Ui.Grid("@", "시리얼", "시각", "누설량(cc/min)", "시험 압력(bar)", "재시험(회)", "*판정");

        public LeakView() : this(new SampleMainViewSource()) { }

        public LeakView(IMainViewSource source) : base("OP30 누설 시험")
        {
            _source = source;
            _scan.Width = S(300);
            _scan.Accepts = c => c.StartsWith("CP2-");
            var hint = Caption("OP10·OP20 OK 시리얼만 · 재시험 " + Spec.RetestMax + "회까지");

            Body.Controls.Add(Titled("최근 시험 결과", _grid));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _leak, _pressure, _retest }, new[] { 46f, 18f, 18f, 18f }));
            Body.Controls.Add(Row(Caption("시리얼"), _scan, hint));

            foreach (LeakResult r in source.RecentLeak()) _grid.Rows.Add(RowOf(r));
            MarkGrid();
            if (source.RecentLeak().Count > 0) Show(source.RecentLeak()[0]);
            _scan.Scanned += OnScanned;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            LeakResult result;
            string reject = _source.ScanLeak(e.Code, out result);
            if (reject != null) { e.Accepted = false; Ui.WarnAfter(this, reject); return; }
            _grid.Rows.Insert(0, RowOf(result));
            MarkGrid();
            Show(result);
        }

        /// <summary>판정 문구 하나를 판정판·표가 같이 쓴다.</summary>
        private static string Reason(LeakResult r)
        {
            if (!r.Valid) return "시험 무효 · 재시험 (압력 " + Spec.F1(r.Pressure) + " bar)";
            StatusKind s = Spec.Leak(r.Leak);
            if (s == StatusKind.Alarm) return "NG · 누설량 상한 초과 " + Spec.F2(r.Leak) + " cc/min (상한 " + Spec.F2(Spec.LeakMax) + ")";
            if (s == StatusKind.Warn) return "OK · 누설 경고 " + Spec.F2(r.Leak) + " cc/min (경고 " + Spec.F2(Spec.LeakWarn) + " 이상)";
            return "OK";
        }

        private static object[] RowOf(LeakResult r)
        {
            return new object[]
            {
                r.Status, r.Serial, Ui.Time(r.Time), Spec.F2(r.Leak), Spec.F1(r.Pressure), r.Retest.ToString(), Reason(r)
            };
        }

        private void MarkGrid()
        {
            var list = _source.RecentLeak();
            for (int i = 0; i < _grid.Rows.Count && i < list.Count; i++)
            {
                LeakResult r = list[i];
                DataGridViewCellCollection c = _grid.Rows[i].Cells;
                Ui.Mark(c[3], Spec.Leak(r.Leak));
                Ui.Mark(c[4], r.Valid ? StatusKind.Run : StatusKind.Warn);
                if (r.Status != StatusKind.Run) Ui.Mark(c[6], r.Status);
            }
        }

        private void Show(LeakResult r)
        {
            StatusKind s = r.Status;
            _judge.Text = !r.Valid ? "시험 무효" : s == StatusKind.Alarm ? "NG" : "OK";
            _judge.Status = !r.Valid ? StatusKind.Warn : s == StatusKind.Alarm ? StatusKind.Alarm : StatusKind.Run;
            string detail = !r.Valid ? "시험 압력 " + Spec.F1(r.Pressure) + " bar (기준 " + Spec.F1(Spec.TestPressureMin) + " ~ " + Spec.F1(Spec.TestPressureMax) + ")"
                : s == StatusKind.Alarm ? "누설량 " + Spec.F2(r.Leak) + " cc/min (상한 " + Spec.F2(Spec.LeakMax) + ")"
                : s == StatusKind.Warn ? "경고 " + Spec.F2(r.Leak) + " cc/min (경고 " + Spec.F2(Spec.LeakWarn) + " 이상)" : "";
            _judge.SubText = detail.Length == 0 ? r.Serial : r.Serial + " · " + detail;

            _leak.Value = r.Valid ? Spec.F2(r.Leak) : "";
            _leak.Status = r.Valid ? s : StatusKind.Stop;
            _pressure.Value = Spec.F1(r.Pressure);
            _pressure.Status = r.Valid ? StatusKind.Run : StatusKind.Warn;
            _retest.Value = r.Retest.ToString();
            _retest.Status = r.Retest > 0 ? StatusKind.Warn : StatusKind.Run;

        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
