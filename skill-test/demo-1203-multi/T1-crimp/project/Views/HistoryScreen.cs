using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>이력 조회: 기간·제품으로 지난 작업 지시 목록. 불량률이 한도를 넘은 줄은 불량률 칸이 굵은 빨강.</summary>
    internal sealed class HistoryScreen : ScreenBase
    {
        private const string AllProducts = "전체";
        private const int DefaultDays = 9;   // 오늘 포함 10일

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public HistoryScreen() : this(new SampleMainViewSource()) { }

        public HistoryScreen(IMainViewSource source) : base("이력 조회")
        {
            _source = source;
            _to.Value = DateTime.Today;
            _from.Value = DateTime.Today.AddDays(-DefaultDays);
            _from.Width = _to.Width = S(160);
            _product.Width = S(220);
            _product.Items.Add(AllProducts);
            foreach (string p in source.GetProducts()) _product.Items.Add(p);
            _product.SelectedIndex = 0;

            var search = Button("조회", ApcButtonVariant.Primary, 100);
            search.Click += (s, e) => Search();

            string[] heads = { "지시", "제품", "시작", "종료", "양품 (EA)", "불량 (EA)", "불량률 (%)", "작업자" };
            string[] names = { "order", "product", "start", "end", "good", "bad", "rate", "operator" };
            for (int i = 0; i < heads.Length; i++) _grid.Columns.Add(names[i], heads[i]);
            foreach (DataGridViewColumn c in _grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("제품"), _product, search));
            Search();
        }

        private void Search()
        {
            _from.Commit();
            _to.Commit();
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string product = _product.SelectedIndex <= 0 ? null : (string)_product.SelectedItem;
            _grid.Rows.Clear();
            foreach (HistoryRow r in _source.SearchHistory(_from.Value, _to.Value, product))
            {
                _grid.Rows.Add(r.OrderNo, r.Product, CrimpRules.DateTimeText(r.StartedAt), CrimpRules.DateTimeText(r.EndedAt),
                    CrimpRules.Qty(r.Good), CrimpRules.Qty(r.Bad), CrimpRules.Percent(CrimpRules.DefectRatePercent(r.Good, r.Bad)), r.OperatorId);
                if (!CrimpRules.IsDefectRateOver(r.Good, r.Bad)) continue;
                DataGridViewCell rate = _grid.Rows[_grid.Rows.Count - 1].Cells[6];
                rate.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                rate.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
            }
        }
    }
}
