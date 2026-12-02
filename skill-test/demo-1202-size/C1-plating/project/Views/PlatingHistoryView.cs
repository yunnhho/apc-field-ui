using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회 창(메인 화면에서 여는 조회 화면). 큰 표라 최대화로 연다.</summary>
    internal sealed class PlatingHistoryForm : ApcForm
    {
        public PlatingHistoryForm() : this(new SampleMainViewSource()) { }

        public PlatingHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "도금 실적 조회";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1366 * s), (int)(768 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new PlatingHistoryView(source));
        }
    }

    /// <summary>조건(기간·도금조·Lot No.·제품 코드) + 실적 표. 알람이 있던 행은 "알람" 칸의 램프·글자로 구분한다.</summary>
    internal sealed class PlatingHistoryView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcScanBox _lotNo = new ApcScanBox();
        private readonly ApcTextBox _product = new ApcTextBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public PlatingHistoryView() : this(new SampleMainViewSource()) { }

        public PlatingHistoryView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _from.Value = source.Now.Date.AddDays(-2);
            _to.Value = source.Now.Date;
            _from.Width = _to.Width = S(160);
            _tank.Items.Add("전체");
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _tank.Width = S(100);
            _lotNo.Width = S(170);
            _product.Width = S(150);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();
            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("도금조"), _tank,
                Caption("Lot No."), _lotNo, Caption("제품 코드"), _product, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _lotNo.Attach(form);   // Lot 바코드를 스캔해 조건에 넣을 수 있다
        }

        private void AddColumns()
        {
            _grid.Columns.Add("tank", "도금조");
            _grid.Columns.Add("rack", "랙");
            _grid.Columns.Add("lot", "Lot No.");
            _grid.Columns.Add("product", "제품 코드");
            _grid.Columns.Add("panels", "판넬 수");
            _grid.Columns.Add("spec", "동두께");
            _grid.Columns.Add("area", "면적(dm²)");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "PV 평균(A)");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("minutes", "도금 시간(분)");
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람" });
            _grid.Columns.Add("worker", "작업자");
            // 열이 14개라 머리글이 잘리지 않게 값 폭에 맞춘 고정 폭, 남는 폭은 작업자 열이 받는다
            int[] widths = { 56, 70, 124, 112, 58, 66, 80, 84, 92, 168, 168, 100, 76 };
            string[] names = { "tank", "rack", "lot", "product", "panels", "spec", "area", "sv", "pv", "start", "end", "minutes", "alarm" };
            for (int i = 0; i < names.Length; i++) _grid.Columns[names[i]].Width = S(widths[i]);
            _grid.Columns["worker"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            var records = _source.SearchRecords(_from.Value, _to.Value, _tank.SelectedIndex, _lotNo.Text.Trim(), _product.Text.Trim());
            _grid.Rows.Clear();
            foreach (var r in records)
            {
                int row = _grid.Rows.Add(r.Tank + "조", r.RackCode, r.LotCode, r.ProductCode, r.Panels, r.CopperSpec,
                    r.AreaDm2.ToString("0.00", CultureInfo.InvariantCulture),
                    r.CurrentSv.ToString("#,0", CultureInfo.InvariantCulture),
                    r.CurrentPvAverage.ToString("#,0", CultureInfo.InvariantCulture),
                    r.Start.ToString("yyyy-MM-dd HH:mm:ss"), r.End.ToString("yyyy-MM-dd HH:mm:ss"), r.Minutes,
                    new ApcLampValue(r.HadAlarm ? StatusKind.Warn : StatusKind.Run, r.HadAlarm ? "있음" : "없음"), r.Worker);
                if (!r.HadAlarm) continue;
                _grid.Rows[row].Cells["pv"].Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
                _grid.Rows[row].Cells["pv"].Style.Font = ApcTheme.GetFont(FontStyle.Bold);
            }
            if (records.Count == 0) ApcDialog.Alert(FindForm(), "조건에 맞는 실적이 없습니다.");
        }
    }
}
