using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>셋업 이력 조회: 기간·작업 지시·슬롯·판정 조건 + 이력 표. 거부 행은 램프 + 빨간 굵은 사유로 구분한다.</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private static readonly string[] VerdictItems = { "전체", "OK", "불일치", "MSL 초과", "보류", "미사용 슬롯" };   // VerdictFilter 순서

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _workOrder = new ApcComboBox();
        private readonly ApcComboBox _slot = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("셋업 이력 조회")
        {
            _source = source;
            _from.Value = _to.Value = DateTime.Today;
            _from.Width = _to.Width = S(160);

            _workOrder.Items.Add("전체");
            foreach (string wo in source.GetHistoryWorkOrders()) _workOrder.Items.Add(wo);
            _slot.Items.Add("전체");
            for (int i = 1; i <= 20; i++) _slot.Items.Add(i.ToString("00"));
            _verdict.Items.AddRange(VerdictItems);
            _workOrder.SelectedIndex = _slot.SelectedIndex = _verdict.SelectedIndex = 0;
            _workOrder.Width = S(200); _slot.Width = S(100); _verdict.Width = S(160);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _grid.Columns.Add("time", "일시");
            _grid.Columns.Add("wo", "작업 지시");
            _grid.Columns.Add("model", "모델");
            _grid.Columns.Add("slot", "슬롯");
            _grid.Columns.Add("reel", "릴 바코드");
            _grid.Columns.Add("part", "부품 코드");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("reason", "사유");
            _grid.Columns.Add("operator", "작업자");
            _grid.Columns.Add("supervisor", "반장");
            _grid.Columns["time"].Width = S(170);
            _grid.Columns["wo"].Width = S(150);
            _grid.Columns["model"].Width = S(100);
            _grid.Columns["slot"].Width = S(70);
            _grid.Columns["reel"].Width = S(250);
            _grid.Columns["part"].Width = S(170);
            _grid.Columns["operator"].Width = S(110);
            _grid.Columns["supervisor"].Width = S(110);
            _grid.Columns["reason"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글 열만 Fill
            _grid.Columns["reason"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("작업 지시"), _workOrder, Caption("슬롯"), _slot,
                Caption("판정"), _verdict, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Fill();
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            Fill();
            if (_grid.Rows.Count == 0) ApcDialog.Alert(FindForm(), "조건에 맞는 이력이 없습니다.");
        }

        private void Fill()
        {
            var query = new HistoryQuery(_from.Value, _to.Value, _workOrder.SelectedIndex <= 0 ? null : (string)_workOrder.SelectedItem,
                _slot.SelectedIndex, (VerdictFilter)_verdict.SelectedIndex);
            _grid.Rows.Clear();
            foreach (ScanRecord r in _source.QueryHistory(query))
            {
                int row = _grid.Rows.Add(r.Time.ToString("yyyy-MM-dd HH:mm:ss"), r.WorkOrder, r.Model, r.Slot.ToString("00"), r.ReelBarcode, r.PartNo,
                    new ApcLampValue(ScanVerdictText.Kind(r.Verdict), ScanVerdictText.Word(r.Verdict)), r.Reason, r.OperatorId, r.SupervisorId);
                if (r.Accepted) continue;
                DataGridViewCell reason = _grid.Rows[row].Cells["reason"];
                reason.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                reason.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
            }
        }
    }
}
