using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회: 조건(기간·도금조·Lot No.·제품 코드) + 결과 표. 알람이 있던 행은 "알람 유무" 칸의 램프 + 글자로 구분한다.</summary>
    internal sealed class ResultHistoryView : ApcTemplateView
    {
        private const int SampleDays = 7;
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lot = new ApcTextBox();
        private readonly ApcTextBox _product = new ApcTextBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public ResultHistoryView() : this(new SampleMainViewSource()) { }

        public ResultHistoryView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _to.Value = new DateTime(2026, 12, 1);
            _from.Value = _to.Value.AddDays(-SampleDays + 1);
            _from.Width = _to.Width = S(160);
            _tank.Items.Add("전체");
            for (int i = 1; i <= 8; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _tank.Width = S(100);
            _lot.Width = S(180);
            _product.Width = S(150);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            string[][] columns =
            {
                new[] { "tank", "도금조" }, new[] { "rack", "랙" }, new[] { "lot", "Lot No." }, new[] { "product", "제품 코드" },
                new[] { "panels", "판넬 수" }, new[] { "spec", "동두께 사양" }, new[] { "area", "면적(dm²)" }, new[] { "sv", "전류 SV(A)" },
                new[] { "pv", "전류 PV 평균(A)" }, new[] { "start", "시작" }, new[] { "end", "완료" }, new[] { "min", "도금 시간(분)" },
            };
            foreach (var c in columns) _grid.Columns.Add(c[0], c[1]);
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람 유무" });
            _grid.Columns.Add("operator", "작업자");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["start"].MinimumWidth = _grid.Columns["end"].MinimumWidth = S(170);
            _grid.Columns["lot"].MinimumWidth = S(120);
            _grid.Columns["pv"].MinimumWidth = S(130);

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank, Caption("Lot No."), _lot,
                Caption("제품 코드"), _product, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Fill();
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            Fill();
        }

        private void Fill()
        {
            _grid.Rows.Clear();
            var rows = _source.SearchResults(_from.Value, _to.Value, _tank.SelectedIndex, _lot.Text.Trim(), _product.Text.Trim());
            foreach (var r in rows)
            {
                var alarm = r.HadAlarm ? new ApcLampValue(StatusKind.Alarm, "있음") : new ApcLampValue(StatusKind.Run, "없음");
                _grid.Rows.Add(r.Tank + "조", r.Rack, r.LotNo, r.ProductCode, r.Panels, r.Spec, PlatingRules.Area(r.AreaDm2), PlatingRules.A(r.SvA),
                    PlatingRules.A(r.PvAvgA), r.Start.ToString(TimeFormat), r.End.ToString(TimeFormat), r.Minutes, alarm, r.Operator);
            }
        }
    }
}
