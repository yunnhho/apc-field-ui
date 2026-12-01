using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회 창(큰 표라 전체 화면으로 연다).</summary>
    internal sealed class ResultHistoryWindow : ApcForm
    {
        public ResultHistoryWindow() : this(new SampleMainViewSource()) { }

        public ResultHistoryWindow(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "도금 실적 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new ResultHistoryView(source));
        }
    }

    internal sealed class ResultHistoryView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lot = new ApcTextBox();
        private readonly ApcTextBox _product = new ApcTextBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public ResultHistoryView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(-9);
            _from.Width = _to.Width = S(160);
            _tank.Width = S(100);
            _lot.Width = S(170);
            _product.Width = S(150);
            _tank.Items.Add("전체");
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (sender, e) => Search();

            _grid.Columns.Add("tank", "도금조");
            _grid.Columns.Add("rack", "랙");
            _grid.Columns.Add("lot", "Lot No.");
            _grid.Columns.Add("product", "제품 코드");
            _grid.Columns.Add("panels", "판넬 수");
            _grid.Columns.Add("spec", "동두께 사양");
            _grid.Columns.Add("area", "면적(dm²)");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "전류 PV 평균(A)");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("min", "도금 시간(분)");
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람 유무" });
            _grid.Columns.Add("op", "작업자");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["start"].MinimumWidth = _grid.Columns["end"].MinimumWidth = S(170);

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank, Caption("Lot No."), _lot,
                Caption("제품 코드"), _product, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            var q = new ResultQuery(_from.Value, _to.Value, _tank.SelectedIndex, _lot.Text.Trim(), _product.Text.Trim());
            _grid.Rows.Clear();
            foreach (var r in _source.QueryResults(q))
            {
                _grid.Rows.Add(r.TankNo + "조", r.Rack, r.LotNo, r.ProductCode, r.Panels, r.CopperSpec, PlatingRules.F2(r.AreaDm2),
                    PlatingRules.F0(r.CurrentSv), PlatingRules.F0(r.CurrentPvAvg), r.StartedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    r.CompletedAt.ToString("yyyy-MM-dd HH:mm:ss"), r.Minutes,
                    r.HadAlarm ? new ApcLampValue(StatusKind.Alarm, "있음") : new ApcLampValue(StatusKind.Run, "없음"), r.Operator);
            }
        }
    }
}
