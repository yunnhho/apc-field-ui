using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 모듈 적층 확정 dialog. 적층 상태(셀 수·거부 셀)는 부른 쪽이 주고 여기서는 읽기 전용으로만 보인다 — 바꿔서 확정을 풀 수 없다.
    /// 12장이 안 찼거나 거부 셀이 남았거나 사원증을 스캔하지 않았으면 확정이 막히고, 막은 이유를 전부 적는다.
    /// </summary>
    internal sealed class StackConfirmDialog : ApcForm
    {
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary, DialogResult = DialogResult.OK };
        private readonly System.Windows.Forms.Label _note;
        private readonly int _stackedCount;
        private readonly int _rejectedSlot;

        // 샘플: 9장 쌓고 10번 자리에 거부 셀이 남은, 사원증도 아직인 막힌 상태
        public StackConfirmDialog() : this("MD-261202-0017", 9, 10, 3.0m) { }

        /// <param name="rejectedSlot">거부 셀이 남은 자리(없으면 0)</param>
        public StackConfirmDialog(string moduleSerial, int stackedCount, int rejectedSlot, decimal maxDeviationMv)
        {
            _stackedCount = stackedCount;
            _rejectedSlot = rejectedSlot;
            SetupDialog("모듈 적층 확정", 680);
            AddFieldRow("모듈 시리얼", ReadOnlyBox(moduleSerial));
            AddFieldRow("셀 수 (장)", ReadOnlyBox(stackedCount + " / " + StackBoard.SlotCount));
            AddFieldRow("최대 편차 (mV)", ReadOnlyBox(maxDeviationMv.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;

            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            ShowState();
        }

        public string Badge { get { return _badge.Text; } }

        private static ApcTextBox ReadOnlyBox(string text)
        {
            return new ApcTextBox { Text = text, ReadOnly = true };
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            if (!BadgePattern.IsMatch(e.Code))
            {
                e.Accepted = false;
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "사원증 바코드가 아닙니다: " + e.Code)));
                return;
            }
            ShowState();
        }

        // 막힌 조건을 전부 적는다("12장 중 9장 · 10번 거부 셀 빼기 · 사원증 스캔")
        private void ShowState()
        {
            var unmet = new List<string>();
            if (_stackedCount < StackBoard.SlotCount) unmet.Add(StackBoard.SlotCount + "장 중 " + _stackedCount + "장");
            if (_rejectedSlot > 0) unmet.Add(_rejectedSlot + "번 거부 셀 빼기");
            if (!BadgePattern.IsMatch(_badge.Text)) unmet.Add("사원증 스캔");
            _confirm.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }
    }
}
