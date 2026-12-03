using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Logic;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 배치 기록 조회: 조건 줄 → 표(Fill) → 선택 배치의 온도·F0 그래프(아래 고정 줄).
    /// 기록은 읽기 전용(HACCP 감사 대응, 수정 기능 없음).
    /// </summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const int ChartHeight = 150;
        private const string All = "전체";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _unit = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Panel _tempTitled;
        private readonly Panel _f0Titled;
        private System.Collections.Generic.IList<BatchRecord> _rows = new BatchRecord[0];

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _from.Value = source.Now.Date.AddDays(-8);
            _to.Value = source.Now.Date;
            _from.Width = _to.Width = S(160);

            _unit.Items.AddRange(new object[] { All, "1호기", "2호기", "3호기", "4호기" });
            _unit.SelectedIndex = 0; _unit.Width = S(110);
            _product.Items.Add(All);
            foreach (string p in source.GetProductNames()) _product.Items.Add(p);
            _product.SelectedIndex = 0; _product.Width = S(260);
            _verdict.Items.AddRange(new object[] { All, "미판정", "출고 가능", "보류", "폐기" });
            _verdict.SelectedIndex = 0; _verdict.Width = S(130);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();

            _tempTitled = Titled("온도 (냉점 PV2, ℃)", _tempChart);
            _f0Titled = Titled("F0 누적 (분)", _f0Chart);
            var charts = Columns(TitledHeight(S(ChartHeight)), new Control[] { _tempTitled, _f0Titled });
            charts.Dock = DockStyle.Bottom;

            Body.Controls.Add(_grid);
            Body.Controls.Add(charts);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _unit, Caption("제품"), _product, Caption("판정"), _verdict, search));
            Body.Controls.SetChildIndex(_grid, 0);

            Search();
            _grid.SelectionChanged += (s, e) => ShowCharts();
            ShowCharts();
        }

        private void AddColumns()
        {
            AddCol("no", "배치 번호", 130);
            AddCol("unit", "호기", 70);
            AddCol("product", "제품", 0);
            AddCol("carts", "카트 수", 80);
            AddCol("start", "시작", 170);
            AddCol("end", "완료", 170);
            AddCol("f0", "최종 F0(분)", 110);
            AddCol("minf0", "최소 F0(분)", 110);
            AddCol("dev", "온도 편차(초)", 120);
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            AddCol("verdict", "판정", 110);
            AddCol("qa", "QA", 100);
            AddCol("judged", "판정 일시", 170);
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void AddCol(string name, string header, int width)
        {
            int i = _grid.Columns.Add(name, header);
            if (width > 0) _grid.Columns[i].Width = ApcTheme.Px(width);
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            int unit = _unit.SelectedIndex;   // 0 전체, 1~4 호기
            string product = _product.SelectedIndex <= 0 ? "" : (string)_product.SelectedItem;
            string verdict = _verdict.SelectedIndex <= 0 ? "" : (string)_verdict.SelectedItem;
            _rows = _source.SearchBatches(_from.Value, _to.Value, unit, product, verdict);

            _grid.Rows.Clear();
            Font bold = ApcTheme.GetFont(FontStyle.Bold);
            foreach (BatchRecord b in _rows)
            {
                BatchStatus st = BatchRules.JudgeBatch(b.FinalF0, b.MinF0, b.TargetF0, b.DeviationSec, b.EmergencyStop);
                int r = _grid.Rows.Add(b.BatchNo, b.Unit + "호기", b.ProductName, b.CartCount, b.Started.ToString("yyyy-MM-dd HH:mm"),
                    b.Finished.ToString("yyyy-MM-dd HH:mm"), BatchRules.F0(b.FinalF0), BatchRules.F0(b.MinF0), b.DeviationSec,
                    new ApcLampValue(BatchRules.ToKind(st), BatchRules.StatusText(st)), b.Verdict, b.QaBadge,
                    b.JudgedAt.HasValue ? b.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
                if (st != BatchStatus.Normal)
                {
                    var style = _grid.Rows[r].Cells["f0"].Style;
                    style.ForeColor = ApcTheme.StatusText(BatchRules.ToKind(st));
                    style.Font = bold;
                }
            }
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void ShowCharts()
        {
            int i = _grid.CurrentRow == null ? -1 : _grid.CurrentRow.Index;
            if (i < 0 || i >= _rows.Count)
            {
                _tempChart.SetValues(new double[0]);
                _f0Chart.SetValues(new double[0]);
                return;
            }
            BatchRecord b = _rows[i];
            _tempTitled.Text = "온도 (냉점 PV2, ℃) · " + b.BatchNo;
            _f0Titled.Text = "F0 누적 (분) · " + b.BatchNo;
            _tempChart.Reference = _source.GetCondition(b.SterCode).Temp;
            _tempChart.XLabels = b.TrendLabels;
            _tempChart.SetValues(b.TempTrend);
            _f0Chart.Reference = b.TargetF0;
            _f0Chart.LowerLimit = b.MinF0;
            _f0Chart.XLabels = b.TrendLabels;
            _f0Chart.SetValues(b.F0Trend);
        }
    }
}
