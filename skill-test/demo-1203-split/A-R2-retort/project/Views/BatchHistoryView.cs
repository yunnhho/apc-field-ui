using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 배치 기록 조회: 조건(기간·호기·제품·판정) → 표(수정 불가) + 선택 배치의 냉점 온도·F0 그래프(표 아래, 같은 화면).
    /// 요구사항서 "그래프를 조회 화면 안에 둘지"는 안에 두는 쪽으로 정했다(창을 따로 열지 않는다).
    /// </summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const string AllText = "전체";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _retort = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Panel _tempCell;
        private readonly Panel _f0Cell;

        public BatchHistoryView() : this(new SampleMainViewSource()) { }

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            DateTime today = source.Now().Date;
            _to.Value = today;
            _from.Value = today.AddDays(-3);
            _from.Width = _to.Width = S(160);
            _retort.Items.AddRange(new object[] { AllText, "1호기", "2호기", "3호기", "4호기" });
            _product.Items.Add(AllText);
            _product.Items.AddRange(source.GetProductNames());
            _verdict.Items.AddRange(new object[] { AllText, "미판정", "출고 가능", "보류", "폐기" });
            _retort.SelectedIndex = _product.SelectedIndex = _verdict.SelectedIndex = 0;
            _retort.Width = S(110);
            _product.Width = S(240);
            _verdict.Width = S(140);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            AddColumns();
            _tempCell = Titled("냉점 온도 (℃)", _tempChart);
            _f0Cell = Titled("F0 누적 (분)", _f0Chart);

            // Fill 먼저, 아래 고정 줄(그래프)은 Dock = Bottom으로 Fill 뒤에, 위 줄(조건)은 마지막에
            Body.Controls.Add(_grid);
            var charts = Columns(TitledHeight(S(150)), new Control[] { _tempCell, _f0Cell });
            charts.Dock = DockStyle.Bottom;
            Body.Controls.Add(charts);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _retort, Caption("제품"), _product, Caption("판정"), _verdict, search));
            Search();
            _grid.SelectionChanged += (s, e) => ShowSelectedTrend();
            ShowSelectedTrend();
        }

        private void AddColumns()
        {
            _grid.Columns.Add("batch", "배치 번호");
            _grid.Columns.Add("retort", "호기");
            _grid.Columns.Add("product", "제품");
            _grid.Columns.Add("carts", "카트 수");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("f0", "최종 F0(분)");
            _grid.Columns.Add("minf0", "최소 F0(분)");
            _grid.Columns.Add("dev", "온도 편차(초)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태", Name = "status" });
            _grid.Columns.Add("verdict", "판정");
            _grid.Columns.Add("qa", "QA");
            _grid.Columns.Add("at", "판정 일시");
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                if (c is ApcLampColumn) continue;
                c.Width = S(c.Name == "batch" ? 150 : c.Name == "start" || c.Name == "end" || c.Name == "at" ? 160 : c.Name == "dev" || c.Name == "minf0" ? 130 : 100);
            }
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글 열 하나만 Fill
            _grid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            var filter = new HistoryFilter
            {
                From = _from.Value, To = _to.Value, Retort = _retort.SelectedIndex,
                Product = Convert.ToString(_product.SelectedItem) == AllText ? "" : Convert.ToString(_product.SelectedItem),
                Verdict = Convert.ToString(_verdict.SelectedItem) == AllText ? "" : Convert.ToString(_verdict.SelectedItem),
            };
            _grid.Rows.Clear();
            foreach (BatchRecord b in _source.SearchBatches(filter)) AddRow(b);
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void AddRow(BatchRecord b)
        {
            SterCondition c = _source.GetCondition(b.SterCode);
            Verdict v = RetortRules.JudgeBatch(b, c);
            int i = _grid.Rows.Add(b.BatchNo, b.Retort + "호기", b.ProductName, b.CartCount, b.Start.ToString("yyyy-MM-dd HH:mm"), b.End.ToString("yyyy-MM-dd HH:mm"),
                b.FinalF0.ToString("0.0"), c.MinF0.ToString("0.0"), b.DeviationSec, new ApcLampValue(v.Status, v.Word),
                b.Verdict == "" ? "미판정" : b.Verdict, b.Qa ?? "", b.DecidedAt.HasValue ? b.DecidedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
            DataGridViewRow row = _grid.Rows[i];
            row.Tag = b;
            Verdict f0 = RetortRules.JudgeF0(b.FinalF0, c);
            if (f0.Status != StatusKind.Run) MarkOutOfSpec(row.Cells["f0"], f0.Status);
            if (b.DeviationSec >= RetortRules.DeviationHoldSeconds) MarkOutOfSpec(row.Cells["dev"], StatusKind.Alarm);
        }

        private static void MarkOutOfSpec(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private void ShowSelectedTrend()
        {
            var b = _grid.CurrentRow == null ? null : _grid.CurrentRow.Tag as BatchRecord;
            if (b == null)
            {
                _tempChart.SetValues(new double[0]);
                _f0Chart.SetValues(new double[0]);
                _tempCell.Text = "냉점 온도 (℃)";
                _f0Cell.Text = "F0 누적 (분)";
                return;
            }
            SterCondition c = _source.GetCondition(b.SterCode);
            _tempChart.Reference = c.Temp;
            _tempChart.XLabels = b.XLabels;
            _tempChart.SetValues(b.TempSeries);
            _f0Chart.Reference = c.TargetF0;
            _f0Chart.LowerLimit = c.MinF0;
            _f0Chart.XLabels = b.XLabels;
            _f0Chart.SetValues(b.F0Series);
            _tempCell.Text = b.BatchNo + " · 냉점 온도 (℃)";
            _f0Cell.Text = b.BatchNo + " · F0 누적 (분)";
        }
    }

    /// <summary>조회 창. 큰 표라 최대화로 연다.</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        public BatchHistoryForm(IMainViewSource source)
        {
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            float s = ApcTheme.Scale;
            Size = new System.Drawing.Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new System.Drawing.Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new BatchHistoryView(source));
        }
    }
}
