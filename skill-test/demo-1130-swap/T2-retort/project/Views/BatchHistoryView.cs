using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Domain;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(큰 표라 최대화로 연다). 조회 화면 본체는 BatchHistoryView.</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        public BatchHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new System.Drawing.Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new System.Drawing.Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new BatchHistoryView(source));
        }
    }

    /// <summary>배치 기록 조회: 기간·호기·제품·판정 조건 + 표.</summary>
    internal sealed class BatchHistoryView : ApcTemplateView
    {
        private const string All = "전체", Undecided = "미판정";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _unit = new ApcComboBox();
        private readonly ApcComboBox _product = new ApcComboBox();
        private readonly ApcComboBox _decision = new ApcComboBox();
        private readonly Label _count = Caption("");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public BatchHistoryView(IMainViewSource source) : base("배치 기록 조회")
        {
            _source = source;
            _to.Value = source.Now.Date;
            _from.Value = source.Now.Date.AddDays(-2);
            _from.Width = _to.Width = S(160);
            _unit.Items.Add(All);
            for (int i = 1; i <= 4; i++) _unit.Items.Add(i + "호기");
            _product.Items.Add(All);
            foreach (var c in Sterilization.Conditions) _product.Items.Add(c.Product);
            _decision.Items.AddRange(new object[] { All, Undecided, "출고 가능", "보류", "폐기" });
            _unit.SelectedIndex = _product.SelectedIndex = _decision.SelectedIndex = 0;
            _unit.Width = _product.Width = _decision.Width = S(150);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _grid.Columns.Add("no", "배치 번호");
            _grid.Columns.Add("unit", "호기");
            _grid.Columns.Add("product", "제품");
            _grid.Columns.Add("carts", "카트 수");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("f0", "최종 F0(분)");
            _grid.Columns.Add("min", "최소 F0(분)");
            _grid.Columns.Add("dev", "온도 편차(초)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("decision", "판정");
            _grid.Columns.Add("qa", "QA");
            _grid.Columns.Add("judged", "판정 일시");
            // 짧은 값 열뿐이면 남는 폭을 고르게 나눈다(램프 열 제외).
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("호기"), _unit, Caption("제품"), _product,
                Caption("판정"), _decision, search, _count));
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
            string productName = _product.SelectedIndex > 0 ? (string)_product.SelectedItem : "";
            string conditionCode = "";
            foreach (var c in Sterilization.Conditions) if (c.Product == productName) conditionCode = c.Code;
            string decision = _decision.SelectedIndex > 0 ? (string)_decision.SelectedItem : "";
            var rows = _source.SearchBatches(new BatchFilter(_from.Value, _to.Value, _unit.SelectedIndex, conditionCode, decision));

            _grid.Rows.Clear();
            foreach (var b in rows)
            {
                var state = b.State;
                int r = _grid.Rows.Add(b.BatchNo, b.Unit + "호기", b.Condition.Product, b.CartCount.ToString(),
                    b.Started.ToString("yyyy-MM-dd HH:mm"), b.Finished.ToString("yyyy-MM-dd HH:mm"),
                    Sterilization.F0Text(b.FinalF0), Sterilization.F0Text(b.Condition.MinF0), b.DeviationSec.ToString(),
                    new ApcLampValue(Sterilization.KindOf(state), Sterilization.StateName(state)),
                    b.Decision.Length == 0 ? Undecided : b.Decision, b.QaName,
                    b.JudgedAt.HasValue ? b.JudgedAt.Value.ToString("yyyy-MM-dd HH:mm") : "");
                if (b.FinalF0 < b.Condition.TargetF0) Emphasize(_grid.Rows[r].Cells["f0"], Sterilization.KindOf(state));
                if (b.DeviationSec >= Sterilization.DeviationHoldSec) Emphasize(_grid.Rows[r].Cells["dev"], StatusKind.Alarm);
            }
            _count.Text = rows.Count + "건";
        }

        // 기준 밖 값 칸: 굵은 상태 글자색(행 배경은 칠하지 않는다)
        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }
    }
}
