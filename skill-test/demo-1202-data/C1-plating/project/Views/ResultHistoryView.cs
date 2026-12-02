using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회: 조건(기간·도금조·Lot No.·제품 코드) + 결과 표. 알람이 있던 행은 "알람" 칸의 램프·굵은 글자로 구분한다.</summary>
    internal sealed class ResultHistoryView : ApcTemplateView
    {
        private const string AllTanks = "전체";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox(), _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lot = new ApcTextBox { MaxLength = 12 }, _product = new ApcTextBox { MaxLength = 20 };
        private readonly Label _count = Caption("");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public ResultHistoryView() : this(new SampleMainViewSource()) { }

        public ResultHistoryView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _from.Value = _source.Now.Date.AddDays(-1);
            _to.Value = _source.Now.Date;
            _from.Width = _to.Width = S(160);
            _tank.Items.Add(AllTanks);
            for (int i = 1; i <= 8; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _tank.Width = S(100);
            _lot.Width = S(150);
            _product.Width = S(170);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();
            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank, Caption("Lot No."), _lot,
                Caption("제품 코드"), _product, search, _count));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private void AddColumns()
        {
            _grid.Columns.Add("tank", "도금조");
            _grid.Columns.Add("rack", "랙");
            _grid.Columns.Add("lot", "Lot No.");
            _grid.Columns.Add("product", "제품 코드");
            _grid.Columns.Add("panels", "판넬 수(장)");
            _grid.Columns.Add("spec", "동두께 사양");
            _grid.Columns.Add("area", "면적(dm²)");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "전류 PV 평균(A)");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("min", "도금 시간(분)");
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람" });
            _grid.Columns.Add("worker", "작업자");
            // 짧은 값 열은 남는 폭을 고르게 나누고, 일시 두 열만 글자 폭에 맞춰 고정
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var name in new[] { "start", "end" })
            {
                _grid.Columns[name].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _grid.Columns[name].Width = S(170);
            }
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            int tankNo = _tank.SelectedIndex;   // 0 = 전체, 1~8 = 조
            var rows = _source.SearchHistory(new HistoryQuery(_from.Value, _to.Value, tankNo, _lot.Text.Trim(), _product.Text.Trim()));
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                int i = _grid.Rows.Add(r.TankNo + "조", r.Rack, r.LotNo, r.ProductCode, r.Panels.ToString(), r.Spec,
                    PlatingRules.Fmt(r.AreaDm2, "0.00"), r.SvA.ToString(), r.PvAvgA.ToString(),
                    r.StartedAt.ToString("yyyy-MM-dd HH:mm:ss"), r.FinishedAt.ToString("yyyy-MM-dd HH:mm:ss"), r.Minutes.ToString(),
                    r.HadAlarm ? new ApcLampValue(StatusKind.Alarm, "있음") : new ApcLampValue(StatusKind.Run, "없음"), r.Worker);
                if (r.HadAlarm)
                {
                    var cell = _grid.Rows[i].Cells["pv"];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
            _count.Text = rows.Count + "건";
        }
    }
}
