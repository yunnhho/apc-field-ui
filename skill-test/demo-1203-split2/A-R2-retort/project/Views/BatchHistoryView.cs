using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(읽기 전용, 수정 불가·3년 보관). 큰 표라 전체 화면으로 연다.</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        public BatchHistoryForm(IMainViewSource source)
        {
            ShowLogo = false;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(ApcTheme.Px(1600), ApcTheme.Px(900));
            MinimumSize = new Size(ApcTheme.Px(1280), ApcTheme.Px(720));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new BatchHistoryView(source));
        }
    }

    /// <summary>조회 조건 줄 + 배치 표 + 선택 배치의 온도·F0 그래프(표 아래).</summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const string All = "전체";
        private const int SearchDays = 6;

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _unit = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _judgement = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill, XLabels = new[] { "시작", "", "완료" } };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0, XLabels = new[] { "시작", "", "완료" } };
        private readonly Panel _tempCell, _f0Cell;

        public BatchHistoryView() : this(new SampleMainViewSource()) { }

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            DateTime today = source.Now.Date;
            _to.Value = today;
            _from.Value = today.AddDays(-(SearchDays - 1));
            _from.Width = _to.Width = S(160);
            _unit.Items.AddRange(new object[] { All, "1호기", "2호기", "3호기", "4호기" });
            _product.Items.Add(All);
            foreach (string p in source.GetProductNames()) _product.Items.Add(p);
            _judgement.Items.AddRange(new object[] { All, "미판정", "출고 가능", "보류", "폐기" });
            _unit.SelectedIndex = _product.SelectedIndex = _judgement.SelectedIndex = 0;
            _unit.Width = S(120); _product.Width = S(240); _judgement.Width = S(150);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();

            _tempCell = Titled("냉점 온도 ℃ (점선 = 살균 온도)", _tempChart);
            _f0Cell = Titled("F0 누적 분 (회색 = 목표, 빨강 = 최소)", _f0Chart);
            var charts = Columns(TitledHeight(S(200)), new Control[] { _tempCell, _f0Cell });
            charts.Dock = DockStyle.Bottom;

            Body.Controls.Add(Titled("배치 기록", _grid));
            Body.Controls.Add(charts);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _unit, Caption("제품"), _product,
                Caption("판정"), _judgement, search));

            Search();
            _grid.SelectionChanged += (s, e) => ShowCharts();
            ShowCharts();
        }

        private void AddColumns()
        {
            AddCol("batch", "배치 번호", 140);
            AddCol("unit", "호기", 70);
            AddCol("product", "제품", 0);
            AddCol("carts", "카트 수", 80);
            AddCol("start", "시작", 150);
            AddCol("end", "완료", 150);
            AddCol("f0", "최종 F0(분)", 110);
            AddCol("minf0", "최소 F0(분)", 110);
            AddCol("dev", "온도 편차(초)", 120);
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            AddCol("judge", "판정", 100);
            AddCol("qa", "QA", 110);
            AddCol("judged", "판정 일시", 150);
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글 열만 Fill
            _grid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void AddCol(string name, string header, int width)
        {
            int i = _grid.Columns.Add(name, header);
            if (width > 0) _grid.Columns[i].Width = S(width);
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string product = _product.SelectedIndex <= 0 ? null : (string)_product.SelectedItem;
            string judgement = _judgement.SelectedIndex <= 0 ? null : (string)_judgement.SelectedItem;
            var rows = _source.SearchBatches(_from.Value, _to.Value, _unit.SelectedIndex, product, judgement);
            _grid.Rows.Clear();
            foreach (BatchRecord r in rows) AddRow(r);
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void AddRow(BatchRecord r)
        {
            SterCondition c = _source.GetCondition(r.SterCode);
            string word;
            StatusKind state = Rules.BatchStatus(r, c, out word);
            int i = _grid.Rows.Add(r.BatchNo, r.Unit + "호기", r.ProductName, r.Carts.Length, r.Start.ToString("yyyy-MM-dd HH:mm"), r.End.ToString("yyyy-MM-dd HH:mm"),
                Rules.F0(r.F0), Rules.F0(c.MinF0), r.DeviationSec.ToString(), new ApcLampValue(state, word), r.Judgement, r.Qa,
                r.JudgedAt.HasValue ? r.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
            Emphasize(_grid.Rows[i].Cells["f0"], Rules.F0Status(r.F0, c.MinF0, c.TargetF0));
            if (r.DeviationSec >= Rules.DeviationHoldSeconds) Emphasize(_grid.Rows[i].Cells["dev"], StatusKind.Alarm);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            if (kind == StatusKind.Run) return;
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void ShowCharts()
        {
            DataGridViewRow row = _grid.CurrentRow;
            BatchRecord r = row == null ? null : _source.GetBatch((string)row.Cells["batch"].Value);
            if (r == null)
            {
                _tempChart.SetValues(new double[0]);
                _f0Chart.SetValues(new double[0]);
                _tempChart.Reference = _f0Chart.Reference = _f0Chart.LowerLimit = null;
                _tempCell.Text = "냉점 온도 ℃";
                _f0Cell.Text = "F0 누적 분";
                return;
            }
            SterCondition c = _source.GetCondition(r.SterCode);
            _tempChart.Reference = c.TempC;
            _f0Chart.Reference = c.TargetF0;
            _f0Chart.LowerLimit = c.MinF0;
            _tempChart.SetValues(_source.GetTemperatureTrend(r.BatchNo));
            _f0Chart.SetValues(_source.GetF0Trend(r.BatchNo));
            _tempCell.Text = r.BatchNo + " 냉점 온도 ℃ (점선 = 살균 온도 " + Rules.Temp(c.TempC) + ")";
            _f0Cell.Text = r.BatchNo + " F0 누적 분 (회색 = 목표 " + Rules.F0(c.TargetF0) + ", 빨강 = 최소 " + Rules.F0(c.MinF0) + ")";
        }
    }
}
