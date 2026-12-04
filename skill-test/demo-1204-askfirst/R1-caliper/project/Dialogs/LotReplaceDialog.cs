using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>자재 LOT 교체: 잔량이 남은 LOT를 바꿔야 할 때. 사유 + 새 LOT 스캔 + 반장 사원증 → 이전 LOT 잔량은 반납으로 기록. 처음 상태 = 막힌 상태.</summary>
    internal sealed class LotReplaceDialog : ApcForm
    {
        private static readonly string[] Reasons = { "불량 자재", "유효기간", "기타" };

        private readonly BomLine _line;
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcScanBox _newLot = new ApcScanBox(), _supervisor = new ApcScanBox();
        private readonly ApcButton _replace = new ApcButton { Text = "교체", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public LotReplaceDialog() : this(new SampleMainViewSource().Bom()[2]) { }

        public LotReplaceDialog(BomLine line)
        {
            _line = line;
            SetupDialog("자재 LOT 교체", 600);

            AddFieldRow("자재", new ApcTextBox { ReadOnly = true, Text = line.Material + " (" + line.Code + ")" });
            AddFieldRow("현재 LOT", new ApcTextBox { ReadOnly = true, Text = line.Lot + " · 잔량 " + Spec.Qty(line.Remain) + "개 → 반납으로 기록" });
            _reason.Items.AddRange(Reasons);   // 사유는 빈 상태로 시작
            AddFieldRow("교체 사유", _reason);
            AddFieldRow("새 LOT", _newLot);
            AddFieldRow("반장 사원증", _supervisor);

            _newLot.Accepts = c => !c.StartsWith("EMP-");
            _supervisor.Accepts = c => c.StartsWith("EMP-");
            _newLot.Attach(this);
            _supervisor.Attach(this);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _replace);

            _newLot.Scanned += (s, e) =>
            {
                if (!e.Code.StartsWith(line.Code + "-L")) { e.Accepted = false; ApcDialog.Warn(this, "BOM 품번이 다릅니다 · " + e.Code); }
                else NewLot = e.Code;
                ShowState();
            };
            _supervisor.Scanned += (s, e) =>
            {
                if (!Spec.IsSupervisor(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "반장 사원증이 아닙니다 · " + e.Code); }
                else Supervisor = e.Code;
                ShowState();
            };
            _reason.SelectedIndexChanged += (s, e) => ShowState();
            _replace.Click += (s, e) => Confirm();
            ShowState();
        }

        public string NewLot { get; private set; }
        public string Supervisor { get; private set; }
        public string Reason { get { return _reason.SelectedItem == null ? "" : _reason.SelectedItem.ToString(); } }

        private void ShowState()
        {
            var unmet = new List<string>();
            if (_reason.SelectedIndex < 0) unmet.Add("사유 선택");
            if (string.IsNullOrEmpty(NewLot)) unmet.Add("새 LOT 스캔");
            if (string.IsNullOrEmpty(Supervisor)) unmet.Add("반장 사원증");
            _replace.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, _line.Material + " " + _line.Lot + " 잔량 " + Spec.Qty(_line.Remain) + "개를 반납으로 기록하고 " + NewLot + "로 교체할까요?",
                "교체", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
