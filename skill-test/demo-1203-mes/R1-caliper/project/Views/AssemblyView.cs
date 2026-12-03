using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>③ OP10·OP20 조립: 시리얼 스캔 → 판정판 + 측정 카드 4 → 불량 등록(Primary, NG일 때) → 오늘 OP별 수 → 최근 20개 결과.</summary>
    internal sealed class AssemblyView : MesView
    {
        private const int ColSerial = 1, ColForce = 3, ColDepth = 4, ColTorque1 = 5, ColAngle1 = 6, ColTorque2 = 7, ColAngle2 = 8;
        private readonly ApcScanBox _scan;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _force, _depth, _bolt1, _bolt2;
        private readonly ApcGrid _grid = NewGrid();
        private readonly ApcButton _defect = Button("불량 등록", ApcButtonVariant.Primary, 160);
        private readonly Label _defectReason = Caption("");
        private AssemblyRecord _current;

        public AssemblyView() : this(new SampleMainViewSource()) { }

        public AssemblyView(IMainViewSource source) : base("OP10·OP20 조립", source)
        {
            string block = source.AssemblyBlockReason();
            _scan = NewScan(320);
            _scan.Enabled = block == null;
            _scan.Scanned += (s, e) => e.Accepted = Measure(e.Code);

            _force = Card("압입력 (OP10)", "kN", "기준 " + Rules.F1(Rules.ForceMin) + " ~ " + Rules.F1(Rules.ForceMax));
            _depth = Card("압입 깊이 (OP10)", "mm", "기준 " + Rules.F2(Rules.DepthMin) + " ~ " + Rules.F2(Rules.DepthMax));
            _bolt1 = Card("볼트 1 토크 (OP20)", "N·m", "");
            _bolt2 = Card("볼트 2 토크 (OP20)", "N·m", "");
            _bolt2.Margin = new Padding(0);

            BuildGrid();
            foreach (var r in source.AssemblyHistory()) AddRow(r, false);
            _defect.Click += (s, e) => RegisterDefect();
            var history = source.AssemblyHistory();
            if (history.Count > 0) Show(history[0]);

            var p = source.Progress();
            var totals = new ApcInfoStrip { Dock = DockStyle.Fill };
            totals.SetItems("오늘 OP10 OK", "OP10 NG", "OP20 OK", "OP20 NG");
            totals.SetValue("오늘 OP10 OK", Rules.Count(p.Op10Ok)); totals.SetValue("OP10 NG", Rules.Count(p.Op10Ng));
            totals.SetValue("OP20 OK", Rules.Count(p.Op20Ok)); totals.SetValue("OP20 NG", Rules.Count(p.Op20Ng));

            Body.Controls.Add(Titled("최근 20개 결과", _grid));
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { totals }));
            Body.Controls.Add(Row(_defect, _defectReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _force, _depth, _bolt1, _bolt2 }, new[] { 36f, 16f, 16f, 16f, 16f }));
            Body.Controls.Add(Row(Caption("시리얼 스캔"), _scan, Caption(block ?? "")));
            AddOrderHeader();
            _judge.Margin = new Padding(0, 0, S(12), 0);
        }

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("serial", "시리얼");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("force", "압입력(kN)");
            _grid.Columns.Add("depth", "압입 깊이(mm)");
            _grid.Columns.Add("t1", "볼트 1 토크(N·m)");
            _grid.Columns.Add("a1", "볼트 1 각도(°)");
            _grid.Columns.Add("t2", "볼트 2 토크(N·m)");
            _grid.Columns.Add("a2", "볼트 2 각도(°)");
            var note = _grid.Columns[_grid.Columns.Add("note", "내용")];
            FillShortColumns(_grid);
            note.FillWeight = 260;
            note.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        /// <summary>OP별 이유: OP10 이유가 있으면 그것, 없으면 OP20 이유. null = 둘 다 OK.</summary>
        private static string VerdictText(AssemblyRecord r)
        {
            string a = Rules.Op10Reason(r), b = Rules.Op20Reason(r);
            return a != null ? "OP10 " + a : b != null ? "OP20 " + b : null;
        }

        private void AddRow(AssemblyRecord r, bool atTop)
        {
            string reason = VerdictText(r);
            object[] cells =
            {
                KindOf(reason), r.Serial, Rules.Time(r.At), Rules.F1(r.Force), Rules.F2(r.Depth),
                Rules.F1(r.Torque1), r.Angle1.ToString(), Rules.F1(r.Torque2), r.Angle2.ToString(), reason == null ? "OK" : "NG · " + reason,
            };
            int row;
            if (atTop) { _grid.Rows.Insert(0, 1); row = 0; }
            else row = _grid.Rows.Add();
            for (int i = 0; i < cells.Length; i++) _grid.Rows[row].Cells[i].Value = cells[i];
            Mark(row, ColForce, Rules.ForceReason(r.Force)); Mark(row, ColDepth, Rules.DepthReason(r.Depth));
            Mark(row, ColTorque1, Rules.TorqueReason(r.Torque1, 1)); Mark(row, ColAngle1, Rules.AngleReason(r.Angle1, 1));
            Mark(row, ColTorque2, Rules.TorqueReason(r.Torque2, 2)); Mark(row, ColAngle2, Rules.AngleReason(r.Angle2, 2));
        }

        private void Mark(int row, int col, string reason)
        {
            if (reason == null) return;
            var cell = _grid.Rows[row].Cells[col];
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void Show(AssemblyRecord r)
        {
            _current = r;
            string reason = VerdictText(r);
            _judge.Text = reason == null ? "OK" : "NG";
            _judge.Status = reason == null ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = reason == null ? r.Serial + " · OP10·OP20 OK" : r.Serial + " · " + reason;

            SetCard(_force, Rules.F1(r.Force), Rules.ForceReason(r.Force));
            SetCard(_depth, Rules.F2(r.Depth), Rules.DepthReason(r.Depth));
            SetBolt(_bolt1, r.Torque1, r.Angle1, 1);
            SetBolt(_bolt2, r.Torque2, r.Angle2, 2);

            _defect.Enabled = reason != null;
            _defectReason.Text = reason == null ? "현재 시리얼 OK · 불량 등록 대상 없음" : "";
        }

        private static void SetCard(ApcValueCard card, string value, string reason)
        {
            card.Value = value;
            card.Status = KindOf(reason);
        }

        private static void SetBolt(ApcValueCard card, double torque, int angle, int bolt)
        {
            string tr = Rules.TorqueReason(torque, bolt), ar = Rules.AngleReason(angle, bolt);
            card.Value = Rules.F1(torque);
            card.Footer = "각도 " + angle + " ° (" + Rules.AngleMin + " ~ " + Rules.AngleMax + ")";
            card.Title = "볼트 " + bolt + " 토크 (" + Rules.F1(Rules.TorqueMin) + " ~ " + Rules.F1(Rules.TorqueMax) + ")";
            card.Status = tr != null || ar != null ? StatusKind.Alarm : StatusKind.Run;
            card.ValueStatus = KindOf(tr);
            card.FooterStatus = KindOf(ar);
        }

        private bool Measure(string serial)
        {
            string reason = Source.CheckAssemblyScan(serial);
            if (reason != null) { WarnAfterScan(reason); return false; }
            var record = Source.ReadAssembly(serial);   // 실제로는 PLC가 결과를 올려 줄 때까지 기다린다
            AddRow(record, true);
            Show(record);
            return true;
        }

        private void RegisterDefect()
        {
            if (_current == null) return;
            string text = VerdictText(_current);
            if (text == null) return;
            var defect = new DefectRecord(_current.Serial, text.StartsWith("OP10", StringComparison.Ordinal) ? "OP10" : "OP20",
                text.Substring(5), "", Source.Now(), "");
            using (var dlg = new DefectRegisterDialog(defect) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), _current.Serial + " 불량 등록 · " + dlg.DefectType + " · " + dlg.Disposition);
        }
    }
}
