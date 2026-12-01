using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(메인에서 여는 큰 표 창).</summary>
    internal sealed class HistoryForm : ApcForm
    {
        public HistoryForm() : this(new SampleMainViewSource()) { }

        public HistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            ShowLogo = false;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 열이 많아 열 이름이 줄바꿈되지 않게
            Controls.Add(new HistoryView(source));
        }
    }

    /// <summary>조회 조건(기간·호기·제품·판정) + 배치 기록 표.</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const string All = "전체";
        private const int DefaultDays = 10;

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _retort = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly Label _count = Caption("");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public HistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(-DefaultDays);
            _from.Width = _to.Width = S(160);
            _retort.Items.AddRange(new object[] { All, "1호기", "2호기", "3호기", "4호기" });
            _product.Items.Add(All);
            foreach (var c in BatchRules.Conditions) _product.Items.Add(c.Product);
            _decision.Items.AddRange(new object[] { All, "출고 가능", "보류", "폐기", "미판정" });
            _retort.SelectedIndex = _product.SelectedIndex = _decision.SelectedIndex = 0;
            _retort.Width = _product.Width = _decision.Width = S(150);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            string[] heads = { "배치 번호", "호기", "제품", "카트 수", "시작", "완료", "최종 F0(분)", "최소 F0(분)", "온도 편차(초)" };
            foreach (var h in heads) _grid.Columns.Add(h, h);
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            foreach (var h in new[] { "판정", "QA", "판정 일시" }) _grid.Columns.Add(h, h);
            // 짧은 값 열뿐이라 램프 열 말고는 모두 Fill
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _retort, Caption("제품"), _product,
                Caption("판정"), _decision, search, _count));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private void Search()
        {
            _from.Commit();
            _to.Commit();
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string decision = _decision.SelectedIndex == 0 ? "" : (string)_decision.SelectedItem;
            var rows = _source.QueryHistory(_from.Value, _to.Value, _retort.SelectedIndex,
                _product.SelectedIndex == 0 ? "" : (string)_product.SelectedItem, decision == "미판정" ? "" : decision);
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                if (decision == "미판정" && r.Decision.Length != 0) continue;
                _grid.Rows.Add(r.BatchNo, r.RetortNo + "호기", r.Condition.Product, r.CartCount,
                    r.Start.ToString("yyyy-MM-dd HH:mm"), r.End.ToString("yyyy-MM-dd HH:mm"),
                    BatchRules.F1(r.F0), BatchRules.F1(r.Condition.MinF0), r.LowSec,
                    new ApcLampValue(r.Auto.Kind, r.Auto.Text), r.Decision, r.Qa,
                    r.JudgedAt.HasValue ? r.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
            }
            _count.Text = _grid.Rows.Count + "건";
        }
    }
}
