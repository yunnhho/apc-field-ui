using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(메인에서 여는 큰 표 창). 전체 화면으로 열어 열 이름이 줄바꿈되지 않게 한다.</summary>
    internal sealed class HistoryForm : ApcForm
    {
        public HistoryForm() : this(new SampleMainViewSource()) { }

        public HistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new HistoryView(source));
        }
    }

    /// <summary>조회 조건(기간·호기·제품·판정) + 배치 표 + 선택 배치의 온도·F0 그래프(표 아래). 기록은 읽기 전용.</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const int ChartHeight = 200;
        private static readonly Judgement?[] JudgementFilters = { null, Judgement.None, Judgement.Release, Judgement.Hold, Judgement.Discard };

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _machine = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _judgement = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly Panel _gridTitled;
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Panel _tempTitled;
        private readonly Panel _f0Titled;
        private IList<KeyValuePair<string, string>> _products;
        private IList<BatchRecord> _rows = new List<BatchRecord>();

        public HistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _from.Value = source.Now.Date.AddDays(-6);
            _to.Value = source.Now.Date;
            _from.Width = _to.Width = S(160);

            _machine.Items.AddRange(new object[] { "전체", "1호기", "2호기", "3호기", "4호기" });
            _products = source.GetProducts();
            _product.Items.Add("전체");
            foreach (var p in _products) _product.Items.Add(p.Value);
            _judgement.Items.AddRange(new object[] { "전체", "미판정", "출고 가능", "보류", "폐기" });
            _machine.SelectedIndex = _product.SelectedIndex = _judgement.SelectedIndex = 0;
            _machine.Width = S(110);
            _product.Width = S(260);
            _judgement.Width = S(130);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumn("batch", "배치 번호", 140, false);
            AddColumn("machine", "호기", 70, false);
            AddColumn("product", "제품", 0, true);
            AddColumn("carts", "카트 수", 80, false);
            AddColumn("start", "시작", 150, false);
            AddColumn("end", "완료", 150, false);
            AddColumn("f0", "최종 F0(분)", 110, false);
            AddColumn("minf0", "최소 F0(분)", 110, false);
            AddColumn("dev", "온도 편차(초)", 120, false);
            _grid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            AddColumn("judge", "판정", 100, false);
            AddColumn("qa", "QA", 100, false);
            AddColumn("judgedAt", "판정 일시", 150, false);
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _gridTitled = Titled("배치 기록", _grid);
            _gridTitled.Dock = DockStyle.Fill;
            _tempTitled = Titled("냉점 온도 (℃)", _tempChart);
            _f0Titled = Titled("F0 누적 (분)", _f0Chart);
            var charts = Columns(TitledHeight(S(ChartHeight)), new Control[] { _tempTitled, _f0Titled });
            charts.Dock = DockStyle.Bottom;

            Body.Controls.Add(_gridTitled);
            Body.Controls.Add(charts);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _machine, Caption("제품"), _product,
                Caption("판정"), _judgement, search, Caption("기록은 수정할 수 없으며 3년 보관됩니다.")));
            Body.Controls.SetChildIndex(_gridTitled, 0);

            Search();
            _grid.SelectionChanged += (s, e) => ShowSeries();
            ShowSeries();
        }

        private void AddColumn(string name, string header, int width, bool leftAligned)
        {
            var col = new DataGridViewTextBoxColumn { Name = name, HeaderText = header };
            if (width > 0) col.Width = S(width);
            if (leftAligned) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _grid.Columns.Add(col);
        }

        private void Search()
        {
            _from.Commit(); _to.Commit();
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string productCode = _product.SelectedIndex <= 0 ? null : _products[_product.SelectedIndex - 1].Key;
            _rows = _source.QueryBatches(_from.Value, _to.Value, _machine.SelectedIndex, productCode, JudgementFilters[_judgement.SelectedIndex]);
            _grid.Rows.Clear();
            foreach (var r in _rows)
            {
                var st = r.State;
                _grid.Rows.Add(r.BatchNo, r.Machine + "호기", r.ProductName, r.Carts, r.Start.ToString("yyyy-MM-dd HH:mm"), r.End.ToString("yyyy-MM-dd HH:mm"),
                    Judge.F0Text(r.F0), Judge.F0Text(r.Condition.MinF0), r.DeviationSec, new ApcLampValue(Judge.StateKind(st), Judge.StateWord(st)),
                    Judge.JudgementWord(r.Judged), r.QaEmp ?? "", r.JudgedAt.HasValue ? r.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
            }
            _gridTitled.Text = "배치 기록 (" + _rows.Count + "건)";
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void ShowSeries()
        {
            var row = _grid.CurrentRow;
            if (row == null || row.Index >= _rows.Count)
            {
                _tempChart.SetValues(new double[0]); _f0Chart.SetValues(new double[0]);
                _tempChart.XLabels = new string[0]; _f0Chart.XLabels = new string[0];
                _f0Chart.Reference = null; _f0Chart.LowerLimit = null;
                return;
            }
            var batch = _rows[row.Index];
            var s = _source.GetSeries(batch);
            var labels = new[] { s.Start.ToString("HH:mm"), s.Start.AddMinutes(s.Temp.Length / 2).ToString("HH:mm"), s.Start.AddMinutes(s.Temp.Length - 1).ToString("HH:mm") };
            _tempTitled.Text = "냉점 온도 (℃) · " + batch.BatchNo;
            _f0Titled.Text = "F0 누적 (분) · " + batch.BatchNo;
            _tempChart.SetValues(s.Temp); _tempChart.XLabels = labels;
            _f0Chart.SetValues(s.F0); _f0Chart.XLabels = labels;
            _f0Chart.Reference = batch.Condition.TargetF0;
            _f0Chart.LowerLimit = batch.Condition.MinF0;
        }
    }
}
