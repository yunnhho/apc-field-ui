using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;

namespace ShipPalletCheck.Views
{
    /// <summary>
    /// ③ 출하 이력 조회: 기간(기본 오늘)·납품처로 조회 → 출하 지시 표(전송 상태) + 선택한 지시의 팔레트 표.
    /// 미전송 건을 골라 재전송한다.
    /// </summary>
    internal sealed class ShipHistoryView : ShipScreen
    {
        private const string AllCustomers = "전체";
        private const int PalletRows = 6;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _customer = new ApcComboBox();
        private readonly ApcGrid _orders = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcGrid _pallets = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcButton _resend = Button("재전송", ApcButtonVariant.Normal, 110);
        private readonly Label _resendReason = Caption("");
        private readonly Panel _palletCell;
        private IList<ShipHistoryRow> _rows = new List<ShipHistoryRow>();

        public ShipHistoryView() : this(new SampleMainViewSource()) { }

        public ShipHistoryView(IMainViewSource source) : base("출하 이력", source, TabHistory, false)
        {
            _from.Value = _to.Value = source.Now.Date;
            _from.Width = _to.Width = S(160);
            _customer.Width = S(260);
            _customer.Items.Add(AllCustomers);
            foreach (string name in source.GetCustomerNames()) _customer.Items.Add(name);
            _customer.SelectedIndex = 0;

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _orders.Columns.Add("order", "출하 지시");
            _orders.Columns.Add("customer", "납품처");
            _orders.Columns.Add("dock", "도크");
            _orders.Columns.Add("pallets", "팔레트 수");
            _orders.Columns.Add("boxes", "박스 수");
            _orders.Columns.Add("closed", "마감 시각");
            _orders.Columns.Add("worker", "작업자");
            _orders.Columns.Add(new ApcLampColumn { HeaderText = "전송 상태" });
            _orders.Columns["order"].Width = S(190);
            _orders.Columns["customer"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _orders.Columns["customer"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _orders.Columns["customer"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _pallets.Columns.Add("no", "팔레트");
            _pallets.Columns.Add("boxes", "박스 수");
            _pallets.Columns.Add("kg", "실측 중량(kg)");
            _pallets.Columns.Add("label", "라벨 발행 시각");
            foreach (DataGridViewColumn c in _pallets.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _palletCell = Titled("선택한 출하 지시의 팔레트", _pallets);
            Search();

            Body.Controls.Add(Titled("출하 지시 (미전송 건은 선택해서 재전송)", _orders, _resendReason, _resend));
            var palletRow = Columns(TitledHeight(ApcGrid.HeightForRows(PalletRows)), new Control[] { _palletCell });
            palletRow.Dock = DockStyle.Bottom;
            Body.Controls.Add(palletRow);
            Body.Controls.Add(Row(Tabs, Caption("기간"), _from, Caption("~"), _to, Caption("납품처"), _customer, search));

            _orders.SelectionChanged += (s, e) => ShowSelected();
            _resend.Click += (s, e) => Resend();
            ShowSelected();
        }

        protected override void Reload() { Search(); }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string customer = _customer.SelectedIndex <= 0 ? null : (string)_customer.SelectedItem;
            _rows = Source.QueryHistory(_from.Value, _to.Value, customer);
            // 하루만 보면 시각만, 여러 날이면 날짜까지
            string timeFormat = _from.Value.Date == _to.Value.Date ? "HH:mm:ss" : "yyyy-MM-dd HH:mm:ss";
            _orders.Rows.Clear();
            foreach (ShipHistoryRow r in _rows)
            {
                var sent = r.Sent ? new ApcLampValue(StatusKind.Run, "전송됨") : new ApcLampValue(StatusKind.Warn, "미전송");
                _orders.Rows.Add(r.OrderNo, r.CustomerName, r.Dock, ShipRules.Count(r.PalletCount), ShipRules.Count(r.BoxCount),
                    r.ClosedAt.ToString(timeFormat), r.Worker, sent);
            }
            if (_orders.Rows.Count > 0) _orders.CurrentCell = _orders.Rows[0].Cells[0];
        }

        private ShipHistoryRow Selected()
        {
            return _orders.CurrentRow == null || _orders.CurrentRow.Index >= _rows.Count ? null : _rows[_orders.CurrentRow.Index];
        }

        private void ShowSelected()
        {
            ShipHistoryRow row = Selected();
            _pallets.Rows.Clear();
            if (row != null)
                foreach (PalletHistoryRow p in Source.GetHistoryPallets(row.OrderNo))
                    _pallets.Rows.Add(p.PalletNo, ShipRules.Count(p.BoxCount), ShipRules.Kg(p.MeasuredKg), p.LabelTime.ToString("HH:mm:ss"));
            _palletCell.Text = row == null ? "선택한 출하 지시의 팔레트" : row.OrderNo + " 의 팔레트";
            _resend.Enabled = row != null && !row.Sent;
            _resendReason.Text = row == null ? "출하 지시를 선택하세요" : row.Sent ? "전송됨 · 재전송 불필요" : "";
        }

        private void Resend()
        {
            ShipHistoryRow row = Selected();
            if (row == null || row.Sent) return;
            if (!ApcDialog.Confirm(FindForm(), row.OrderNo + " 출하 실적을 ERP로 재전송할까요?", "재전송", ApcButtonVariant.Primary)) return;
            ActionResult r = Source.Resend(row.OrderNo);
            if (r.Ok) ApcDialog.Alert(FindForm(), row.OrderNo + " 재전송 완료");
            else ApcDialog.Warn(FindForm(), "재전송 실패 · " + r.Message);
            Search();
        }
    }
}
