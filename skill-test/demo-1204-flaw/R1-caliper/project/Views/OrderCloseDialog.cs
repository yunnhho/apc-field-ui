using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 작업지시 마감: 수량·자재 LOT 사용·박스 수를 읽기 전용으로 보여 주고, 마감 조건(열린 박스·미처리 불량)과
    /// 미달 마감(양품 &lt; 지시 → 반장 사원증)을 글로 막는다. 마감하면 MES 실적 API로 보낸다(POST /wo/{id}/result).
    /// </summary>
    internal sealed class OrderCloseDialog : ApcForm
    {
        private readonly ApcScanBox _supervisor = new ApcScanBox();
        private readonly ApcButton _close = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly bool _short;
        private readonly Gate _gate;

        public OrderCloseDialog() : this(new SampleMainViewSource()) { }

        private OrderCloseDialog(IMainViewSource src)
            : this(src.CurrentOrder, src.Counts(), src.LotUsage(), src.ClosedBoxes + 1, src.CloseGate()) { }

        public OrderCloseDialog(WorkOrderInfo order, DayCounts counts, IList<string[]> lotUsage, int boxes, Gate gate)
        {
            SetupDialog("작업지시 마감", 640);
            _gate = gate;
            _short = order.Good < order.Qty;

            var strip = new ApcInfoStrip();
            strip.SetItems("작업지시", "품번", "지시(EA)", "양품(EA)");
            strip.SetValue("작업지시", order.No);
            strip.SetValue("품번", order.PartNo);
            strip.SetValue("지시(EA)", Judges.Qty(order.Qty));
            strip.SetValue("양품(EA)", Judges.Qty(order.Good));
            AddContent(strip);
            var strip2 = new ApcInfoStrip();
            strip2.SetItems("불량(EA)", "폐기(EA)", "박스(개)", "구분");
            strip2.SetValue("불량(EA)", Judges.Qty(counts.Defects));
            strip2.SetValue("폐기(EA)", Judges.Qty(counts.Scrapped));
            strip2.SetValue("박스(개)", Judges.Qty(boxes));
            strip2.SetValue("구분", _short ? "미달 마감" : "정상 마감");
            AddContent(strip2);

            AddContent(SectionTitle("자재 LOT별 사용 수량"));
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(lotUsage.Count) };
            grid.Columns.Add("mat", "자재");
            grid.Columns.Add("lot", "LOT");
            grid.Columns.Add("qty", "사용(개)");
            foreach (DataGridViewColumn c in grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var u in lotUsage) grid.Rows.Add(u[0], u[1], Judges.Qty(int.Parse(u[2])));
            AddContent(grid);

            if (_short)
            {
                AddContent(SectionTitle("미달 마감 승인"));
                AddFieldRow("반장 사원증", _supervisor);
                _supervisor.Accepts = Judges.IsBadge;
                _supervisor.Attach(this);
                _supervisor.Scanned += OnSupervisor;
            }

            _close.Click += (s, e) =>
            {
                if (ApcDialog.Confirm(this, order.No + " 작업지시를 마감하고 MES로 실적을 보낼까요?", "마감", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
            };
            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _close);
            ShowState();
        }

        public string Supervisor { get; private set; }

        private void OnSupervisor(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            bool ok = Judges.ValidBadge(code) && Judges.IsSupervisor(code);
            e.Accepted = ok;
            Supervisor = ok ? code : null;
            if (ok) _supervisor.Text = code;
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다: " + code)));
            ShowState();
        }

        private void ShowState()
        {
            string note = _gate.Allowed ? "" : _gate.Reason;
            if (_short && Supervisor == null) note += (note.Length > 0 ? " · " : "") + "미달 마감 · 반장 사원증 전";
            _note.Text = note;
            _note.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text);
            _close.Enabled = note.Length == 0;
        }
    }
}
