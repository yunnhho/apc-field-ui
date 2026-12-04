using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ③ OP10·OP20 조립: 현재 시리얼 판정판(화면 폭 전체, 남는 높이 전부) → 스캔 + [불량 등록] Primary → 현재 시리얼 측정값·오늘 집계 → 최근 20개 결과(스크롤 없이 20행).
    /// 요구사항서는 판정판 높이의 절반 이상과 20행 동시 표시를 함께 요구한다 — 1920×1080에서는 20행이 우선이고 판정판은 남는 높이를 쓴다(확인 질문).
    /// </summary>
    internal sealed class AssemblyView : CaliperView
    {
        private const int ResultRows = 20;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan;
        private readonly ApcButton _defect = Button("불량 등록", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = ReasonCaption();
        private readonly ApcGrid _grid = NewGrid("note");
        private readonly ApcInfoStrip _measure = new ApcInfoStrip { Dock = DockStyle.None }, _counts = new ApcInfoStrip { Dock = DockStyle.None };
        private string _ngSerial;

        public AssemblyView() : this(new SampleMainViewSource()) { }

        public AssemblyView(IMainViewSource source) : base("조립 · OP10 · OP20", source)
        {
            _scan = NewScan(320, OnScanned);
            BuildGrid();
            BuildStrips();

            Body.Controls.Add(BuildEquipment());
            var infoRow = Row(_measure, _counts);
            infoRow.Dock = DockStyle.Bottom;
            Body.Controls.Add(infoRow);
            var table = Columns(TitledHeight(ApcGrid.HeightForRows(ResultRows)), new Control[] { Titled("최근 20개 결과", _grid) });
            table.Dock = DockStyle.Bottom;
            Body.Controls.Add(table);
            Body.Controls.Add(Row(Caption("시리얼"), _scan, _defect, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(2);

            _defect.Click += (s, e) => RegisterDefect();
            ShowLatest();
        }

        /// <summary>OP별 설비 가동 상태·알람 타일(조립 화면 안). 알람은 타일의 상태 글로 읽는다.</summary>
        private Control BuildEquipment()
        {
            var tiles = Source.Equipment().Select(u => (Control)new ApcStatusTile { Text = u.Name + "  " + u.StateWord, Status = u.Status }).ToArray();
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Transparent };
            cell.Controls.Add(Columns(S(96), tiles));
            return cell;
        }

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            foreach (var c in new[] { "serial|시리얼", "op|공정", "time|시각", "force|압입력(kN)", "depth|압입 깊이(mm)", "t1|볼트1 토크(N·m)",
                "a1|볼트1 각도(°)", "t2|볼트2 토크(N·m)", "a2|볼트2 각도(°)", "note|내용" })
                _grid.Columns.Add(c.Split('|')[0], c.Split('|')[1]);
            FinishColumns(_grid);
            foreach (var r in Source.RecentAssembly())
            {
                string why = Judges.AssemblyReason(r);
                int row = _grid.Rows.Add(new ApcLampValue(why == null ? StatusKind.Run : StatusKind.Alarm, why == null ? "OK" : "NG"),
                    r.Serial, r.Op, Judges.Time(r.At), Judges.Kn(r.Force), Judges.Mm(r.Depth), Judges.Nm(r.Torque1), Judges.Angle(r.Angle1),
                    Judges.Nm(r.Torque2), Judges.Angle(r.Angle2), why ?? "");
                var cells = _grid.Rows[row].Cells;
                if (!double.IsNaN(r.Force) && !Judges.ForceOk(r.Force)) MarkBad(cells[4], StatusKind.Alarm);
                if (!double.IsNaN(r.Depth) && !Judges.DepthOk(r.Depth)) MarkBad(cells[5], StatusKind.Alarm);
                if (!double.IsNaN(r.Torque1) && !Judges.TorqueOk(r.Torque1)) MarkBad(cells[6], StatusKind.Alarm);
                if (r.Angle1 >= 0 && !Judges.AngleOk(r.Angle1)) MarkBad(cells[7], StatusKind.Alarm);
                if (!double.IsNaN(r.Torque2) && !Judges.TorqueOk(r.Torque2)) MarkBad(cells[8], StatusKind.Alarm);
                if (r.Angle2 >= 0 && !Judges.AngleOk(r.Angle2)) MarkBad(cells[9], StatusKind.Alarm);
            }
        }

        private void BuildStrips()
        {
            _measure.SetItems("압입력(kN)", "압입 깊이(mm)", "볼트1 토크(N·m)", "볼트1 각도(°)", "볼트2 토크(N·m)", "볼트2 각도(°)");
            _counts.SetItems("OP10 OK · NG(EA)", "OP20 OK · NG(EA)");
            var c = Source.Counts();
            _counts.SetValue("OP10 OK · NG(EA)", Judges.Qty(c.Op10Ok) + " · " + Judges.Qty(c.Op10Ng));
            _counts.SetValue("OP20 OK · NG(EA)", Judges.Qty(c.Op20Ok) + " · " + Judges.Qty(c.Op20Ng));
            _counts.Width = _counts.PreferredWidth;
        }

        /// <summary>최신 결과로 판정판·측정값·Primary 상태를 그린다(조립 막힘이면 막힘 이유가 우선).</summary>
        private void ShowLatest()
        {
            var gate = Source.AssemblyGate();
            _scan.Enabled = gate.Allowed;
            if (!gate.Allowed)
            {
                _judge.Status = StatusKind.Stop; _judge.Text = "조립 불가"; _judge.SubText = gate.Reason;
                _defect.Enabled = false; _reason.Text = "";
                return;
            }
            var rows = Source.RecentAssembly();
            if (rows.Count == 0) { _judge.Status = StatusKind.Stop; _judge.Text = "READY"; _judge.SubText = "시리얼을 스캔하세요"; _defect.Enabled = false; return; }
            var latest = rows[0];
            var op10 = rows.FirstOrDefault(r => r.Serial == latest.Serial && r.Op == "OP10") ?? latest;
            string why = Judges.AssemblyReason(latest) ?? Judges.AssemblyReason(op10);
            bool ng = why != null;
            _judge.Status = ng ? StatusKind.Alarm : StatusKind.Run;
            _judge.Text = ng ? "NG" : "OK";
            _judge.SubText = ng ? latest.Serial + " · " + latest.Op + " " + why : latest.Serial + " · " + latest.Op + " 완료";
            _measure.SetValue("압입력(kN)", Judges.Kn(op10.Force));
            _measure.SetValue("압입 깊이(mm)", Judges.Mm(op10.Depth));
            _measure.SetValue("볼트1 토크(N·m)", Judges.Nm(latest.Torque1));
            _measure.SetValue("볼트1 각도(°)", Judges.Angle(latest.Angle1));
            _measure.SetValue("볼트2 토크(N·m)", Judges.Nm(latest.Torque2));
            _measure.SetValue("볼트2 각도(°)", Judges.Angle(latest.Angle2));
            _measure.Width = _measure.PreferredWidth;
            _ngSerial = ng ? latest.Serial : null;
            _defect.Enabled = ng;
            _reason.Text = ng ? "" : "NG 없음";
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            string problem = null;
            if (!code.StartsWith("CP2-", StringComparison.Ordinal)) problem = "시리얼이 아닙니다 · " + code;
            else if (Source.RecentAssembly().Any(r => r.Serial == code && r.Op == "OP20" && Judges.AssemblyReason(r) == null)) problem = "이미 완료 · " + code;
            if (problem != null) { e.Accepted = false; WarnAfterScan(problem); return; }
            _judge.Status = StatusKind.Stop;
            _judge.Text = "측정 대기";
            _judge.SubText = code + " · 설비 결과 대기";
            _defect.Enabled = false;
            _reason.Text = "NG 없음";
        }

        private void RegisterDefect()
        {
            var d = Source.PendingDefects().FirstOrDefault(p => p.Serial == _ngSerial);
            if (d == null) return;
            using (var dlg = new DefectRegisterDialog(d))
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), d.Serial + " 불량을 등록했습니다. (" + dlg.DefectType + " · " + dlg.Disposition + ")");
        }
    }
}
