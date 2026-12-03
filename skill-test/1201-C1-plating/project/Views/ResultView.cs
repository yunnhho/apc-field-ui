using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;
using PlatingLotTracker.Domain;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 도금 실적 조회: 조건 줄(기간·도금조·Lot No.·제품 코드 + [조회]) + 실적 표.
    /// 알람이 있던 행은 "알람" 열의 램프 + 글자("있음")로 구분한다(행 배경은 칠하지 않는다).
    /// </summary>
    internal sealed class ResultView : ApcTemplateView
    {
        private const string AllTanks = "전체";
        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lotNo = new ApcTextBox { Width = S(200), MaxLength = 12 };
        private readonly ApcTextBox _product = new ApcTextBox { Width = S(160), MaxLength = 20 };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public ResultView() : this(new SampleMainViewSource()) { }

        public ResultView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = _to.Value.AddDays(-6);
            _from.Width = _to.Width = S(160);
            _tank.Items.Add(AllTanks);
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _tank.Width = S(110);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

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
            _grid.Columns.Add("minutes", "도금 시간(분)");
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람" });
            _grid.Columns.Add("operator", "작업자");
            // 짧은 값 열뿐이라 램프 열 말고는 모두 Fill, 일시 열만 가중치를 더 준다
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                if (c is ApcLampColumn) continue;
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                c.FillWeight = c.Name == "start" || c.Name == "end" ? 150 : c.Name == "lot" || c.Name == "pv" ? 120 : 90;
            }

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank, Caption("Lot No."), _lotNo,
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
            int tank = _tank.SelectedIndex;   // 0 = 전체, 1~8 = 도금조
            var rows = _source.SearchResults(new ResultQuery(_from.Value, _to.Value, tank, _lotNo.Text.Trim(), _product.Text.Trim()));
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                _grid.Rows.Add(r.Tank + "조", r.Rack, r.LotNo, r.ProductCode, r.Panels.ToString(CultureInfo.InvariantCulture), r.Spec,
                    PlatingRules.Num(r.AreaDm2, "0.00"), r.Sv.ToString(CultureInfo.InvariantCulture), r.PvAverage.ToString(CultureInfo.InvariantCulture),
                    r.StartedAt.ToString("yyyy-MM-dd HH:mm:ss"), r.CompletedAt.ToString("yyyy-MM-dd HH:mm:ss"), r.Minutes.ToString(CultureInfo.InvariantCulture),
                    new ApcLampValue(r.HadAlarm ? StatusKind.Alarm : StatusKind.Run, r.HadAlarm ? "있음" : "없음"), r.Operator);
            }
            if (rows.Count == 0) ApcDialog.Alert(FindForm(), "조건에 맞는 실적이 없습니다.");
        }
    }

    /// <summary>실적 조회 창: 전체 화면으로 열어 넓은 표의 열 이름이 줄바꿈되지 않게 한다.</summary>
    internal sealed class ResultForm : ApcForm
    {
        public ResultForm() : this(new SampleMainViewSource()) { }

        public ResultForm(IMainViewSource source)
        {
            TitleText = "도금 실적 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new System.Drawing.Size(ApcTheme.Px(1600), ApcTheme.Px(900));
            MinimumSize = new System.Drawing.Size(ApcTheme.Px(1024), ApcTheme.Px(640));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new ResultView(source));
        }
    }
}
