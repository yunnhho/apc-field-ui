using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>작업지시 마감: 수량·박스·자재 LOT 사용량을 읽기 전용으로 보여 준다. 열린 박스·미처리 불량이 있으면 막고, 양품이 지시에 못 미치면 반장 사원증이 필요하다.</summary>
    internal sealed class OrderCloseDialog : MesDialog
    {
        private const int SupervisorFieldWidth = 240;
        private readonly ApcScanBox _supervisor;
        private readonly ApcButton _close = Primary("마감");
        private readonly Label _note;
        private readonly string _blocked;
        private readonly bool _short;
        private readonly string _orderId;

        public OrderCloseDialog() : this(new SampleMainViewSource()) { }

        private OrderCloseDialog(IMainViewSource source) : this(source.CurrentOrder(), source.Progress(), source.LotUsage()) { }

        public OrderCloseDialog(WorkOrderRow order, OrderProgress p, IList<LotUsageRow> usage)
        {
            _orderId = order.Id;
            _blocked = Rules.CloseBlock(p.OpenBox, p.OpenDefects);
            _short = p.Good < order.Qty;
            SetupDialog("작업지시 마감", 720);

            AddContent(Strip(new[] { "작업지시", "품번", "박스" }, new[] { order.Id, order.PartNo, "마감 " + (p.Packed / Rules.BoxSize) + " · 열린 " + (p.OpenBox.Length == 0 ? "없음" : p.OpenBox) }));
            AddContent(Strip(new[] { "지시", "양품", "불량", "폐기" },
                new[] { Rules.Count(order.Qty) + " EA", Rules.Count(p.Good) + " EA", Rules.Count(p.Ng) + " EA", Rules.Count(p.Discarded) + " EA" }));

            AddContent(SectionTitle("자재 LOT별 사용 수량"));
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(usage.Count) };
            grid.Columns.Add("mat", "자재");
            grid.Columns.Add("lot", "LOT");
            grid.Columns.Add("used", "사용 수량(개)");
            foreach (DataGridViewColumn c in grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var u in usage) grid.Rows.Add(u.Material, u.Lot, Rules.Count(u.Used));
            AddContent(grid);

            if (_short)
            {
                AddContent(SectionTitle("미달 마감 승인"));
                _supervisor = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
                _supervisor.Scanned += AcceptSupervisor;
                _supervisor.Width = APC.UI.Theming.ApcTheme.Px(SupervisorFieldWidth);
                AddFieldRow("반장 사원증", _supervisor, Hint("양품 " + Rules.Count(p.Good) + " < 지시 " + Rules.Count(order.Qty)));
                _supervisor.TextChanged += (s, e) => UpdateState();
            }

            SetFooter(NewCancel(), _close);
            _note = SetFooterNote();
            _close.Click += (s, e) => ConfirmClose();
            UpdateState();
        }

        private void UpdateState()
        {
            bool needBadge = _short && (_supervisor == null || !Rules.IsSupervisor(CodeOf(_supervisor)));
            string reason = Unmet(_blocked, needBadge ? "미달 마감 · 반장 사원증" : "");
            _close.Enabled = reason.Length == 0;
            if (_note != null) _note.Text = reason;
        }

        private void ConfirmClose()
        {
            string kind = _short ? "미달 마감" : "마감";
            if (ApcDialog.Confirm(this, _orderId + " " + kind + "할까요? MES 실적 API(POST /wo/{id}/result)로 실적을 전송합니다.", "마감", ApcButtonVariant.Primary))
                DialogResult = DialogResult.OK;
        }
    }
}
