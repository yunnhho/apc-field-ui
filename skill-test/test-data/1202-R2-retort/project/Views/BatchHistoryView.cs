using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 배치 기록 조회: 조건 줄(기간·호기·제품·판정, [조회] + [QA 판정]) → 배치 표 → 고른 배치의 온도·F0 그래프(표 아래, 같은 화면).
    /// 기록은 수정할 수 없다(표는 읽기 전용, QA 판정만 새로 남긴다). 첫 행을 고른 상태로 시작해 그래프가 비지 않는다.
    /// </summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const string All = "전체";
        private const string Unjudged = "미판정";
        private const int ChartHeight = 150;
        private static readonly string[] Decisions = { All, Unjudged, "출고 가능", "보류", "폐기" };

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox(), _to = new ApcDateBox();
        private readonly ApcComboBox _retort = new ApcComboBox(), _product = new ApcComboBox(), _decision = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcButton _qa = Button("QA 판정", ApcButtonVariant.Normal, 120);
        private readonly Label _qaReason = Caption("");
        private readonly Label _chartBatch = Caption("");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };

        public BatchHistoryView() : this(new SampleMainViewSource()) { }

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = _to.Value.AddDays(-2);
            _from.Width = _to.Width = S(160);
            _retort.Items.Add(All); for (int i = 1; i <= 4; i++) _retort.Items.Add(i + "호기");
            _product.Items.Add(All); _product.Items.AddRange(source.GetProducts());
            _decision.Items.AddRange(Decisions);
            _retort.SelectedIndex = _product.SelectedIndex = _decision.SelectedIndex = 0;
            _retort.Width = S(110); _product.Width = S(240); _decision.Width = S(130);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            ConfigureGrid();

            var charts = new Control[] { Titled("온도 (℃)", _tempChart, _chartBatch), Titled("F0 누적 (분)", _f0Chart, Caption("회색 점선 = 목표 F0 · 빨간 점선 = 최소 F0")) };
            var bottom = Columns(TitledHeight(S(ChartHeight), true), charts);
            bottom.Dock = DockStyle.Bottom;

            Body.Controls.Add(_grid);
            Body.Controls.Add(bottom);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _retort, Caption("제품"), _product, Caption("판정"), _decision, search, _qa, _qaReason));
            Body.Controls.SetChildIndex(_grid, 0);

            Search();
            search.Click += (s, e) => Search();
            _grid.SelectionChanged += (s, e) => ShowSelected();
            _qa.Click += (s, e) => Judge();
            ShowSelected();
        }

        private void ConfigureGrid()
        {
            _grid.Columns.Add("no", "배치 번호"); _grid.Columns.Add("unit", "호기"); _grid.Columns.Add("product", "제품"); _grid.Columns.Add("carts", "카트 수");
            _grid.Columns.Add("start", "시작"); _grid.Columns.Add("end", "완료"); _grid.Columns.Add("f0", "최종 F0(분)"); _grid.Columns.Add("minF0", "최소 F0(분)");
            _grid.Columns.Add("dev", "온도 편차(초)"); _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태", Name = "status" });
            _grid.Columns.Add("decision", "판정"); _grid.Columns.Add("qa", "QA"); _grid.Columns.Add("judgedAt", "판정 일시");
            int[] widths = { 130, 70, 0, 80, 150, 150, 110, 110, 120, 0, 100, 80, 150 };
            for (int i = 0; i < widths.Length; i++) if (widths[i] > 0) _grid.Columns[i].Width = S(widths[i]);
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date) { ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다."); return; }
            int retort = _retort.SelectedIndex;   // 0 = 전체, 1~4 = 호기
            string product = _product.SelectedIndex <= 0 ? null : (string)_product.SelectedItem;
            string decision = _decision.SelectedIndex <= 0 ? null : (string)_decision.SelectedItem;
            _grid.Rows.Clear();
            foreach (var b in _source.SearchBatches(_from.Value, _to.Value, retort, product, decision))
            {
                var v = b.Verdict;
                int i = _grid.Rows.Add(b.BatchNo, b.RetortNo + "호기", b.ProductName, b.CartCount, b.Start.ToString("yyyy-MM-dd HH:mm"), b.End.ToString("yyyy-MM-dd HH:mm"),
                    Limits.F0(b.F0), Limits.F0(b.Condition.MinF0), b.DeviationSec, new ApcLampValue(v.Kind, v.Word), b.Decision, b.QaName ?? "",
                    b.JudgedAt.HasValue ? b.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
                _grid.Rows[i].Tag = b;
                MarkOutOfSpec(_grid.Rows[i], b);
            }
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        // 최소 F0 미만·편차 60초 이상인 칸은 굵은 상태 글자색(행 배경은 칠하지 않는다)
        private static void MarkOutOfSpec(DataGridViewRow row, BatchRecord b)
        {
            if (b.F0 < b.Condition.MinF0) Emphasize(row.Cells["f0"], StatusKind.Alarm);
            else if (b.F0 < b.Condition.TargetF0) Emphasize(row.Cells["f0"], StatusKind.Warn);
            if (b.DeviationSec >= Limits.AutoHoldDeviationSec) Emphasize(row.Cells["dev"], StatusKind.Alarm);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private BatchRecord SelectedBatch
        {
            get { return _grid.CurrentRow == null || !_grid.CurrentRow.Selected ? null : _grid.CurrentRow.Tag as BatchRecord; }
        }

        private void ShowSelected()
        {
            var b = SelectedBatch;
            _tempChart.SetValues(b == null ? new double[0] : b.TempTrend);
            _f0Chart.SetValues(b == null ? new double[0] : b.F0Trend);
            _tempChart.Reference = b == null ? (double?)null : b.Condition.Temperature;
            _f0Chart.Reference = b == null ? (double?)null : b.Condition.TargetF0;
            _f0Chart.LowerLimit = b == null ? (double?)null : b.Condition.MinF0;
            var labels = b == null ? null : new[] { b.Start.ToString("HH:mm"), b.End.ToString("HH:mm") };
            _tempChart.XLabels = labels; _f0Chart.XLabels = labels;
            _chartBatch.Text = b == null ? "" : b.BatchNo;

            bool canJudge = b != null && b.Decision == Unjudged;
            _qa.Enabled = canJudge;
            _qaReason.Text = b == null ? "배치를 고르세요" : canJudge ? "" : "이미 판정된 배치";
        }

        private void Judge()
        {
            var b = SelectedBatch;
            if (b == null || b.Decision != Unjudged) return;
            using (var dlg = new QaJudgeDialog(b, _source.FindQaName))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SendJudgement(dlg.Result);
                var row = _grid.CurrentRow;
                row.Cells["decision"].Value = dlg.Result.Decision;
                row.Cells["qa"].Value = dlg.Result.QaName;
                row.Cells["judgedAt"].Value = dlg.Result.JudgedAt.ToString("yyyy-MM-dd HH:mm");
                row.Tag = new BatchRecord(b.BatchNo, b.RetortNo, b.ProductName, b.Condition, b.CartCount, b.Quantity, b.Start, b.End, b.F0, b.DeviationSec,
                    dlg.Result.Decision, dlg.Result.QaName, dlg.Result.JudgedAt, b.Events, b.TempTrend, b.F0Trend);
                ShowSelected();
            }
        }
    }
}
