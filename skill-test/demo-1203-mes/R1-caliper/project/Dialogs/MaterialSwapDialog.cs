using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>자재 LOT 교체: 사유 선택 + 새 LOT 스캔 + 반장 사원증 → 이전 LOT 잔량을 반납으로 기록하고 새 LOT 투입.</summary>
    internal sealed class MaterialSwapDialog : MesDialog
    {
        private readonly BomLine _line;
        private readonly ApcComboBox _reason = ChoiceBox("불량 자재", "유효기간", "기타");
        private readonly ApcScanBox _newLot, _supervisor;
        private readonly ApcButton _swap = Primary("교체");
        private readonly Label _note;

        public MaterialSwapDialog() : this(new BomLine("GPN-10", "가이드 핀", 2, "GPN-10-L261029", 18, new DateTime(2026, 12, 3, 9, 48, 12), new DateTime(2027, 4, 27))) { }

        public MaterialSwapDialog(BomLine line)
        {
            _line = line;
            SetupDialog("자재 LOT 교체", 660);

            AddContent(Strip(new[] { "자재", "현재 LOT", "잔량" }, new[] { line.Name + " (" + line.Code + ")", line.Lot, Rules.Count(line.Remaining) + "개" }));

            AddContent(SectionTitle("교체 내용"));
            AddFieldRow("사유", _reason);
            _newLot = BadgeBox(c => c.Contains("-L") && !c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _newLot.Scanned += OnNewLot;
            AddFieldRow("새 LOT 스캔", _newLot);

            AddContent(SectionTitle("승인"));
            _supervisor = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _supervisor.Scanned += AcceptSupervisor;
            AddFieldRow("반장 사원증", _supervisor);

            SetFooter(NewCancel(), _swap);
            _note = SetFooterNote();
            _reason.SelectedIndexChanged += (s, e) => UpdateState();
            _newLot.TextChanged += (s, e) => UpdateState();
            _supervisor.TextChanged += (s, e) => UpdateState();
            _swap.Click += (s, e) => Swap();
            UpdateState();
        }

        public string NewLot { get { return _newLot.Text; } }
        public string Reason { get { return Convert.ToString(_reason.SelectedItem); } }

        private void OnNewLot(object sender, ScanEventArgs e)
        {
            if (!e.Code.StartsWith(_line.Code + "-L", StringComparison.Ordinal))
            {
                e.Accepted = false;
                WarnAfterScan("다른 자재의 LOT입니다 · " + e.Code + " (" + _line.Name + " " + _line.Code + " 필요)");
            }
            else if (e.Code == _line.Lot)
            {
                e.Accepted = false;
                WarnAfterScan("현재 투입 중인 LOT입니다 · " + e.Code);
            }
        }

        private void UpdateState()
        {
            string reason = Unmet(_reason.SelectedIndex < 0 ? "사유 선택" : "", _newLot.Text.Length == 0 ? "새 LOT 스캔" : "",
                Rules.IsSupervisor(CodeOf(_supervisor)) ? "" : "반장 사원증 스캔");
            _swap.Enabled = reason.Length == 0;
            if (_note != null) _note.Text = reason;
        }

        private void Swap()
        {
            string message = "이전 LOT " + _line.Lot + " 잔량 " + Rules.Count(_line.Remaining) + "개를 반납으로 기록하고 " + _newLot.Text + "를 투입할까요?";
            if (ApcDialog.Confirm(this, message, "교체", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
        }
    }
}
