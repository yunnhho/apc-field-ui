using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(조회 창 = 큰 표를 담는 ApcForm: 최대화로 열어 열 이름이 줄바꿈되지 않게).</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        internal BatchHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new BatchHistoryView(source));
        }
    }

    /// <summary>HistoryView 템플릿 기반: 조건 줄(기간·호기·제품·판정 + 조회) → 표(남은 높이).</summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const string All = "전체";
        private static readonly string[] VerdictFilters = { All, Verdicts.Release, Verdicts.Hold, Verdicts.Scrap, "판정 대기" };

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _retort = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public BatchHistoryView() : this(new SampleMainViewSource()) { }

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(-3);
            _from.Width = _to.Width = S(160);

            _retort.Items.Add(All);
            for (int no = 1; no <= 4; no++) _retort.Items.Add(no + "호기");
            _product.Items.Add(All);
            foreach (var c in SterilConditions.All) _product.Items.Add(c.Product);
            _verdict.Items.AddRange(VerdictFilters);
            _retort.SelectedIndex = _product.SelectedIndex = _verdict.SelectedIndex = 0;
            _retort.Width = S(110); _product.Width = S(140); _verdict.Width = S(140);

            var search = Button("조회", ApcButtonVariant.Primary, 90);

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
            _grid.Columns.Add("judged", "판정 일시");
            // 짧은 값 열뿐이면 램프 열을 뺀 나머지가 남는 폭을 고르게 나눈다.
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _retort, Caption("제품"), _product, Caption("판정"), _verdict, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
            search.Click += (s, e) => Search();
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            int retortNo = _retort.SelectedIndex;   // 0 = 전체, 1~4 = 호기
            string product = _product.SelectedIndex <= 0 ? null : (string)_product.SelectedItem;
            string verdict = _verdict.SelectedIndex <= 0 ? null : (string)_verdict.SelectedItem;
            _grid.Rows.Clear();
            foreach (var b in _source.SearchBatches(_from.Value, _to.Value, retortNo, product, verdict))
            {
                string why;
                var auto = RetortRules.AutoVerdictOf(b.FinalF0, b.Condition, b.DeviationSec, b.AbnormalStop, out why);
                var state = new ApcLampValue(RetortRules.ToStatus(auto), auto == AutoVerdict.Hold ? "보류" : auto == AutoVerdict.Caution ? "주의" : "정상");
                _grid.Rows.Add(b.BatchNo, b.RetortNo + "호기", b.Product, b.CartCount, b.StartedAt.ToString("yyyy-MM-dd HH:mm"), b.FinishedAt.ToString("yyyy-MM-dd HH:mm"),
                    b.FinalF0.ToString("0.0"), b.Condition.MinF0.ToString("0.0"), b.DeviationSec, state, b.Verdict ?? "판정 대기",
                    b.QaId ?? "", b.JudgedAt == null ? "" : b.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm"));
            }
        }
    }
}
