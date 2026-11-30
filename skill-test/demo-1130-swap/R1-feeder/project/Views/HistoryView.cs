using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>셋업 이력 조회: 기간·작업 지시·슬롯·판정 조건 + 이력 표(거부 행은 판정 램프와 사유 글자색으로 구분).</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const int SlotCount = 20;
        private const string All = "전체";
        private static readonly ScanResult?[] ResultFilter = { null, ScanResult.Ok, ScanResult.Mismatch, ScanResult.MslExceeded, ScanResult.Hold, ScanResult.UnusedSlot };

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _workOrder = new ApcComboBox();
        private readonly ApcComboBox _slot = new ApcComboBox();
        private readonly ApcComboBox _result = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("셋업 이력 조회")
        {
            _source = source;
            _to.Value = DateTime.Today;
            _from.Value = DateTime.Today.AddDays(-7);
            _from.Width = _to.Width = S(160);

            _workOrder.Items.Add(All);
            _workOrder.Items.AddRange(source.WorkOrders());
            _slot.Items.Add(All);
            for (int i = 1; i <= SlotCount; i++) _slot.Items.Add(i.ToString("00"));
            _result.Items.Add(All);
            for (int i = 1; i < ResultFilter.Length; i++) _result.Items.Add(FeederRules.Word(ResultFilter[i].Value));
            _workOrder.SelectedIndex = _slot.SelectedIndex = _result.SelectedIndex = 0;
            _workOrder.Width = S(190);
            _slot.Width = S(110);
            _result.Width = S(170);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _grid.Columns.Add("time", "일시");
            _grid.Columns.Add("wo", "작업 지시");
            _grid.Columns.Add("model", "모델");
            _grid.Columns.Add("slot", "슬롯");
            _grid.Columns.Add("reel", "릴 바코드");
            _grid.Columns.Add("part", "부품 코드");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정", Name = "verdict" });
            _grid.Columns.Add("reason", "거부 사유");
            _grid.Columns.Add("operator", "작업자");
            _grid.Columns.Add("supervisor", "반장");
            SetWidth("time", 165); SetWidth("wo", 140); SetWidth("model", 90); SetWidth("slot", 65);
            SetWidth("reel", 245); SetWidth("part", 170); SetWidth("operator", 100); SetWidth("supervisor", 100);
            // 긴 글 열(사유)만 Fill, 나머지는 고정 폭
            _grid.Columns["reason"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["reason"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("작업 지시"), _workOrder,
                Caption("슬롯"), _slot, Caption("판정"), _result, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private void SetWidth(string name, int px)
        {
            _grid.Columns[name].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            _grid.Columns[name].Width = ApcTheme.Px(px);
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string wo = _workOrder.SelectedIndex <= 0 ? null : (string)_workOrder.SelectedItem;
            int slot = _slot.SelectedIndex;   // 0 = 전체, 1~20 = 슬롯 번호
            var records = _source.QueryHistory(_from.Value, _to.Value, wo, slot, ResultFilter[_result.SelectedIndex]);
            _grid.Rows.Clear();
            foreach (var r in records) AddRow(r);
        }

        private void AddRow(SetupRecord r)
        {
            bool rejected = r.Result != ScanResult.Ok;
            StatusKind kind = rejected ? StatusKind.Alarm : (r.LowRemain ? StatusKind.Warn : StatusKind.Run);
            string word = FeederRules.Word(r.Result);
            int idx = _grid.Rows.Add(r.Time.ToString("yyyy-MM-dd HH:mm:ss"), r.WorkOrder, r.Model, r.Slot.ToString("00"), r.ReelBarcode,
                r.PartNo, new ApcLampValue(kind, word), r.Reason, r.Operator, r.Supervisor);
            if (rejected)
            {
                var cell = _grid.Rows[idx].Cells["reason"];
                cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
            }
        }
    }
}
