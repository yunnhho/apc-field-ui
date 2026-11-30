using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회: 기간·도금조·Lot No.·제품 코드 조건 + 결과 표(알람 있던 행은 램프+"있음").</summary>
    internal sealed class ResultView : ApcTemplateView
    {
        private const int DefaultDays = 2;   // 기본 조회 기간(오늘 포함)

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lotNo = new ApcTextBox();
        private readonly ApcTextBox _product = new ApcTextBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public ResultView() : this(new SampleMainViewSource()) { }

        public ResultView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(1 - DefaultDays);
            _from.Width = _to.Width = S(160);
            _tank.Items.Add("전체");
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _tank.Width = S(100);
            _lotNo.Width = S(170);
            _product.Width = S(170);
            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();
            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank,
                Caption("Lot No."), _lotNo, Caption("제품 코드"), _product, search));
            Search();
        }

        private void AddColumns()
        {
            string[] heads = { "도금조", "랙", "Lot No.", "제품 코드", "판넬 수", "동두께 사양", "면적(dm²)", "전류 SV(A)", "전류 PV 평균(A)", "시작", "완료", "도금 시간(분)" };
            float[] weights = { 70, 80, 130, 120, 70, 90, 90, 90, 110, 170, 170, 100 };
            for (int i = 0; i < heads.Length; i++)
            {
                int idx = _grid.Columns.Add("c" + i, heads[i]);
                _grid.Columns[idx].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                _grid.Columns[idx].FillWeight = weights[i];
            }
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "알람 유무" });
            int op = _grid.Columns.Add("op", "작업자");
            _grid.Columns[op].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns[op].FillWeight = 80;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            int tankNo = _tank.SelectedIndex;   // 0 = 전체, 1~8 = 조
            var rows = _source.SearchResults(new ResultQuery(_from.Value, _to.Value, tankNo, _lotNo.Text.Trim(), _product.Text.Trim()));
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                _grid.Rows.Add(r.TankNo + "조", r.Rack, r.LotNo, r.ProductCode, r.Panels, r.Spec, r.AreaDm2.ToString("0.00"),
                    r.SvA.ToString("#,0"), r.PvAvgA.ToString("#,0"), r.Start.ToString("yyyy-MM-dd HH:mm:ss"), r.End.ToString("yyyy-MM-dd HH:mm:ss"),
                    r.Minutes, new ApcLampValue(r.HadAlarm ? StatusKind.Alarm : StatusKind.Run, r.HadAlarm ? "있음" : "없음"), r.Operator);
            }
        }
    }
}
