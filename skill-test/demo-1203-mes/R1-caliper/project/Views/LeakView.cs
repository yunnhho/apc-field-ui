using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>④ OP30 누설 시험: 시리얼 스캔 → 판정판 + 누설량·시험 압력 카드 → 불량 등록(Primary, NG일 때) → 오늘 집계 → 시험 이력.</summary>
    internal sealed class LeakView : MesView
    {
        private readonly ApcScanBox _scan;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _leak = Card("누설량", "cc/min", "");
        private readonly ApcValueCard _pressure = Card("시험 압력", "bar", "기준 " + Rules.F1(Rules.PressureMin) + " ~ " + Rules.F1(Rules.PressureMax));
        private readonly ApcGrid _grid = NewGrid();
        private readonly ApcButton _defect = Button("불량 등록", ApcButtonVariant.Primary, 160);
        private readonly Label _defectReason = Caption("");
        private LeakRecord _current;

        public LeakView() : this(new SampleMainViewSource()) { }

        public LeakView(IMainViewSource source) : base("OP30 누설 시험", source)
        {
            _scan = NewScan(320);
            _scan.Scanned += (s, e) => e.Accepted = Test(e.Code);
            _pressure.Margin = new Padding(0);
            _judge.Margin = new Padding(0, 0, S(12), 0);

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("serial", "시리얼");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("attempt", "시도(회)");
            _grid.Columns.Add("leak", "누설량(cc/min)");
            _grid.Columns.Add("press", "시험 압력(bar)");
            var note = _grid.Columns[_grid.Columns.Add("note", "내용")];
            FillShortColumns(_grid);
            note.FillWeight = 220;
            note.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            var history = source.LeakHistory();
            foreach (var r in history) AddRow(r, false);
            _defect.Click += (s, e) => RegisterDefect();
            if (history.Count > 0) Show(history[0]);

            var p = source.Progress();
            var totals = new ApcInfoStrip { Dock = DockStyle.Fill };
            totals.SetItems("오늘 OK", "NG", "시험 무효");
            totals.SetValue("오늘 OK", Rules.Count(p.Good)); totals.SetValue("NG", Rules.Count(p.Op30Ng));
            totals.SetValue("시험 무효", Rules.Count(p.LeakInvalid));

            Body.Controls.Add(Titled("시험 이력", _grid));
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { totals }));
            Body.Controls.Add(Row(_defect, _defectReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _leak, _pressure }, new[] { 40f, 30f, 30f }));
            Body.Controls.Add(Row(Caption("시리얼 스캔"), _scan));
            AddOrderHeader();
        }

        private static StatusKind KindOf(LeakVerdict v)
        {
            return v == LeakVerdict.Ok ? StatusKind.Run : v == LeakVerdict.Ng ? StatusKind.Alarm : StatusKind.Warn;
        }

        private static string Note(LeakVerdict v)
        {
            return v == LeakVerdict.Ok ? "OK" : v == LeakVerdict.Caution ? "OK · 경고" : v == LeakVerdict.Ng ? "NG · 누설량 상한 초과" : "시험 무효 · 재시험";
        }

        private void AddRow(LeakRecord r, bool atTop)
        {
            var v = Rules.Leak(r.Leak, r.Pressure);
            object[] cells = { KindOf(v), r.Serial, Rules.Time(r.At), r.Attempt, Rules.F2(r.Leak), Rules.F1(r.Pressure), Note(v) };
            int row;
            if (atTop) { _grid.Rows.Insert(0, 1); row = 0; }
            else row = _grid.Rows.Add();
            for (int i = 0; i < cells.Length; i++) _grid.Rows[row].Cells[i].Value = cells[i];
            if (v == LeakVerdict.Ng) Emphasize(_grid.Rows[row].Cells[4], StatusKind.Alarm);
            if (v == LeakVerdict.Invalid) Emphasize(_grid.Rows[row].Cells[5], StatusKind.Alarm);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void Show(LeakRecord r)
        {
            _current = r;
            var v = Rules.Leak(r.Leak, r.Pressure);
            string leak = Rules.F2(r.Leak), press = Rules.F1(r.Pressure);
            _leak.Title = "누설량 · " + r.Serial;
            _leak.Value = leak;
            _pressure.Value = press;
            _pressure.Status = v == LeakVerdict.Invalid ? StatusKind.Alarm : StatusKind.Run;
            _leak.Status = v == LeakVerdict.Invalid ? StatusKind.Stop : KindOf(v);   // 시험이 무효면 누설량은 판정하지 않는다
            switch (v)
            {
                case LeakVerdict.Ng:
                    _judge.Text = "NG"; _judge.Status = StatusKind.Alarm;
                    _judge.SubText = r.Serial + " · 상한 초과 " + leak + " cc/min (상한 " + Rules.F2(Rules.LeakMax) + ")";
                    break;
                case LeakVerdict.Invalid:
                    _judge.Text = "시험 무효"; _judge.Status = StatusKind.Warn;
                    _judge.SubText = r.Serial + " · 재시험 · 압력 " + press + " bar (" + Rules.F1(Rules.PressureMin) + " ~ " + Rules.F1(Rules.PressureMax) + ")";
                    break;
                case LeakVerdict.Caution:
                    _judge.Text = "OK"; _judge.Status = StatusKind.Warn;
                    _judge.SubText = "경고 · 누설량 " + leak + " cc/min (경고 " + Rules.F2(Rules.LeakCaution) + " 이상)";
                    break;
                default:
                    _judge.Text = "OK"; _judge.Status = StatusKind.Run;
                    _judge.SubText = r.Serial + " · 누설량 " + leak + " cc/min";
                    break;
            }
            _defect.Enabled = v == LeakVerdict.Ng;
            _defectReason.Text = v == LeakVerdict.Ng ? "" : v == LeakVerdict.Invalid ? "시험 무효 · 같은 시리얼을 다시 스캔" : "현재 시리얼 NG 아님";
        }

        private bool Test(string serial)
        {
            string reason = Source.CheckLeakScan(serial);
            if (reason != null) { WarnAfterScan(reason); return false; }
            var record = Source.ReadLeak(serial);   // 실제로는 시험기가 결과를 보낼 때까지 기다린다
            AddRow(record, true);
            Show(record);
            return true;
        }

        private void RegisterDefect()
        {
            if (_current == null || Rules.Leak(_current.Leak, _current.Pressure) != LeakVerdict.Ng) return;
            var defect = new DefectRecord(_current.Serial, "OP30", "누설량", Rules.F2(_current.Leak) + " cc/min", _current.At, "");
            using (var dlg = new DefectRegisterDialog(defect) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), _current.Serial + " 불량 등록 · " + dlg.DefectType + " · " + dlg.Disposition);
        }
    }
}
