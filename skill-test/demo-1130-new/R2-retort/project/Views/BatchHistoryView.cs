using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 배치 기록 조회: 조건 줄 → 결과 표(Fill) → 아래에 선택 배치의 냉점 온도·누적 F0 그래프(조회 화면 안).
    /// 기록은 읽기 전용(수정 버튼 없음).
    /// </summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const int ChartHeight = 200;
        private static readonly string[] VerdictItems = { "전체", "미판정", "출고 가능", "보류", "폐기" };

        private readonly IMainViewSource _source;
        private IList<BatchRecord> _rows = new List<BatchRecord>();
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _retort = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, MultiSelect = false };
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill };

        public BatchHistoryView() : this(new SampleMainViewSource()) { }

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(-2);
            _from.Width = _to.Width = S(160);
            _retort.Width = S(110); _product.Width = S(250); _verdict.Width = S(140);
            _retort.Items.AddRange(new object[] { "전체", "1호기", "2호기", "3호기", "4호기" });
            _product.Items.Add("전체");
            foreach (string p in source.GetProducts()) _product.Items.Add(p);
            _verdict.Items.AddRange(VerdictItems);
            _retort.SelectedIndex = _product.SelectedIndex = _verdict.SelectedIndex = 0;

            _grid.Columns.Add("batch", "배치 번호");
            _grid.Columns.Add("retort", "호기");
            _grid.Columns.Add("product", "제품");
            _grid.Columns.Add("carts", "카트 수");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("f0", "최종 F0(분)");
            _grid.Columns.Add("min", "최소 F0(분)");
            _grid.Columns.Add("dev", "온도 편차(초)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("verdict", "판정");
            _grid.Columns.Add("qa", "QA");
            _grid.Columns.Add("qatime", "판정 일시");
            // 긴 글(제품)만 Fill·왼쪽, 나머지는 고정 폭
            foreach (var w in new[] { new { n = "batch", w = 140 }, new { n = "retort", w = 70 }, new { n = "carts", w = 80 }, new { n = "start", w = 170 }, new { n = "end", w = 170 },
                new { n = "f0", w = 110 }, new { n = "min", w = 110 }, new { n = "dev", w = 120 }, new { n = "verdict", w = 100 }, new { n = "qa", w = 100 }, new { n = "qatime", w = 170 } })
            {
                _grid.Columns[w.n].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _grid.Columns[w.n].Width = S(w.w);
            }
            _grid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            // Fill 먼저, 아래 고정 줄(Bottom), 그다음 위 줄
            Body.Controls.Add(Titled("배치 목록", _grid));
            var charts = Columns(TitledHeight(S(ChartHeight)), new Control[] { Titled("선택 배치 냉점 온도 (℃) · 회색 점선 = 살균 온도", _tempChart), Titled("선택 배치 누적 F0 (분) · 회색 점선 = 목표, 빨간 점선 = 최소", _f0Chart) });
            charts.Dock = DockStyle.Bottom;
            Body.Controls.Add(charts);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _retort, Caption("제품"), _product, Caption("판정"), _verdict, search));

            Search();
            _grid.SelectionChanged += (s, e) => ShowTrend();
            ShowTrend();
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            var query = new BatchQuery(_from.Value, _to.Value, _retort.SelectedIndex, _product.SelectedIndex <= 0 ? null : (string)_product.SelectedItem, (VerdictFilter)_verdict.SelectedIndex);
            _rows = _source.QueryBatches(query);
            _grid.Rows.Clear();
            foreach (BatchRecord r in _rows)
            {
                _grid.Rows.Add(r.BatchNo, r.Retort + "호기", r.ProductName, r.CartCount, BatchRules.DateTimeText(r.Start), BatchRules.DateTimeText(r.End),
                    BatchRules.F0(r.FinalF0), BatchRules.F0(r.MinF0), r.DeviationSec, new ApcLampValue(BatchRules.StateKind(r.State), BatchRules.StateText(r.State)),
                    BatchRules.VerdictText(r.Verdict), r.QaId ?? "", r.QaTime.HasValue ? BatchRules.DateTimeText(r.QaTime.Value) : "");
            }
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void ShowTrend()
        {
            if (_grid.CurrentRow == null || _grid.CurrentRow.Index >= _rows.Count)
            {
                _tempChart.SetValues(new double[0]); _f0Chart.SetValues(new double[0]);
                return;
            }
            BatchTrend t = _source.GetBatchTrend(_rows[_grid.CurrentRow.Index].BatchNo);
            _tempChart.Reference = t.Setpoint; _tempChart.XLabels = t.XLabels; _tempChart.SetValues(t.ColdTemp);
            _f0Chart.Reference = t.TargetF0; _f0Chart.LowerLimit = t.MinF0; _f0Chart.XLabels = t.XLabels; _f0Chart.SetValues(t.F0);
        }
    }
}
