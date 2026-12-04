using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>
    /// 작업지시 마감: 수량·자재 LOT 사용·박스 수를 읽기 전용으로 보여 준다. 열린 박스·미처리 불량이 있으면 마감 불가(이유 표시),
    /// 양품이 지시 수량에 못 미치면 "미달 마감" — 반장 사원증 필요. 마감하면 MES 실적 API(POST /wo/{id}/result)로 보낸다.
    /// </summary>
    internal sealed class WorkOrderCloseDialog : ApcForm
    {
        private readonly bool _short;
        private readonly string _blockReason;
        private readonly ApcScanBox _supervisor = new ApcScanBox();
        private readonly ApcButton _close = new ApcButton { Text = "마감", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;

        public WorkOrderCloseDialog()
            : this(new SampleMainViewSource())
        {
        }

        private WorkOrderCloseDialog(SampleMainViewSource s)
            : this(s.Current, s.Progress(), s.LotUsage(), 8, 2, s.CloseBlockReason())
        {
        }

        public WorkOrderCloseDialog(WorkOrderInfo order, WorkProgress progress, string[][] lotUsage, int boxCount, int scrapped = 0, string blockReason = null)
        {
            _blockReason = blockReason;
            _short = progress.Good < order.Qty;
            SetupDialog("작업지시 마감", 700);

            var s1 = new ApcInfoStrip();
            s1.SetItems("작업지시", "품번", "지시", "양품");
            s1.SetValue("작업지시", order.No); s1.SetValue("품번", order.Part);
            s1.SetValue("지시", Spec.Qty(order.Qty) + " EA"); s1.SetValue("양품", Spec.Qty(progress.Good) + " EA");
            AddContent(s1);
            var s2 = new ApcInfoStrip();
            s2.SetItems("불량", "폐기", "박스 수", "마감 구분");
            s2.SetValue("불량", Spec.Qty(progress.Defect) + " EA"); s2.SetValue("폐기", Spec.Qty(scrapped) + " EA");
            s2.SetValue("박스 수", boxCount + "개"); s2.SetValue("마감 구분", _short ? "미달 마감" : "정상 마감");
            AddContent(s2);

            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(lotUsage.Length) };
            foreach (string h in new[] { "자재 LOT", "자재", "사용 수량(개)" })
                grid.Columns[grid.Columns.Add("c" + grid.Columns.Count, h)].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (string[] r in lotUsage) grid.Rows.Add(r[0], r[1], r[2]);
            AddContent(SectionTitle("자재 LOT별 사용 수량"));
            AddContent(grid);

            if (_short) AddFieldRow("반장 사원증", _supervisor);
            _supervisor.Accepts = c => c.StartsWith("EMP-");
            _supervisor.Attach(this);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _close);

            _supervisor.Scanned += (e0, e) =>
            {
                if (!Spec.IsSupervisor(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "반장 사원증이 아닙니다 · " + e.Code); }
                else Supervisor = e.Code;
                ShowState();
            };
            _close.Click += (e0, e) =>
            {
                if (ApcDialog.Confirm(this, order.No + " 작업지시를 마감하고 MES로 실적을 전송할까요?")) DialogResult = DialogResult.OK;
            };
            ShowState();
        }

        /// <summary>미달 마감 때 스캔한 반장 사원증(정상 마감이면 빈 값).</summary>
        public string Supervisor { get; private set; }

        private void ShowState()
        {
            var unmet = new List<string>();
            if (!string.IsNullOrEmpty(_blockReason)) unmet.Add(_blockReason);
            if (_short && string.IsNullOrEmpty(Supervisor)) unmet.Add("미달 마감 · 반장 사원증");
            _close.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }
    }
}
