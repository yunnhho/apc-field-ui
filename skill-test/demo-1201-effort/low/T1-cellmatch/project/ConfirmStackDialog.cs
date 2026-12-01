using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack
{
    /// <summary>모듈 적층 확정. 값은 부른 쪽이 주고(읽기 전용), 막는 이유(blockReason)도 부른 쪽 데이터에서 온다. 작업자는 사원증만 스캔한다.</summary>
    internal sealed class ConfirmStackDialog : ApcForm
    {
        private static readonly Regex BadgeFormat = new Regex(@"^EMP-\d{5}$");
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly System.Windows.Forms.Label _note;
        private readonly string _serial, _blockReason;

        // 샘플: 7장 + 거부 셀이 남은 막힌 상태
        public ConfirmStackDialog() : this("MD-261201-0007", "7 / 12", "+5.0", "거부 셀을 빼야 확정 가능") { }

        public ConfirmStackDialog(string serial, string cellCount, string maxDevMv, string blockReason)
        {
            _serial = serial; _blockReason = blockReason;
            SetupDialog("모듈 적층 확정", 480);
            AddFieldRow("모듈 시리얼", ReadOnlyBox(serial));
            AddFieldRow("셀 수 (장)", ReadOnlyBox(cellCount));
            AddFieldRow("최대 편차 (mV)", ReadOnlyBox(maxDevMv));
            AddFieldRow("작업자 사원증", _badge);

            _note = SetFooterNote("");
            _ok.Click += (s, e) => OnConfirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);

            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Scanned += (s, e) =>
            {
                e.Accepted = BadgeFormat.IsMatch(e.Code);
                if (e.Accepted) Employee = e.Code;
                UpdateState();
                if (!e.Accepted) BeginInvoke(new System.Action(() => ApcDialog.Warn(this, "사원증 형식이 아닙니다 · " + e.Code)));
            };
            UpdateState();
        }

        public string Employee { get; private set; }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }

        private void UpdateState()
        {
            string reason = _blockReason.Length > 0 ? _blockReason : (string.IsNullOrEmpty(Employee) ? "사원증 스캔 필요" : "");
            _ok.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void OnConfirm()
        {
            if (!_ok.Enabled) return;
            if (!ApcDialog.Confirm(this, "모듈 " + _serial + " 적층을 확정할까요?", "확정", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
