using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 모듈 적층 확정 dialog: 모듈 시리얼·셀 수·최대 편차는 메인 화면이 준 값을 읽기 전용으로 보이고, 입력은 작업자 사원증 스캔 하나뿐이다.
    /// 12장이 안 쌓였거나 거부 셀이 자리에 남아 있으면 확정 버튼이 막히고 이유가 버튼 왼쪽에 나온다(선행 조건은 데이터로만 받는다).
    /// </summary>
    internal sealed class ConfirmStackDialog : ApcForm
    {
        private static readonly Regex BadgeFormat = new Regex(@"^EMP-\d{5}$");

        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly string _moduleSerial;
        private readonly int _stacked, _slotCount, _rejectedSlot;

        // 샘플: 7장 쌓고 8번 자리에 거부 셀이 남은 상태 → 확정이 막힌 모습
        public ConfirmStackDialog() : this("MD-261201-0007", 7, CellJudge.SlotCount, 5.0m, 0.05m, 8) { }

        /// <param name="rejectedSlot">거부 셀이 남은 자리(1부터), 없으면 0.</param>
        public ConfirmStackDialog(string moduleSerial, int stacked, int slotCount, decimal maxVoltageDevMv, decimal maxResistanceDevMohm, int rejectedSlot)
        {
            _moduleSerial = moduleSerial;
            _stacked = stacked;
            _slotCount = slotCount;
            _rejectedSlot = rejectedSlot;
            SetupDialog("모듈 적층 확정", 560);

            AddFieldRow("모듈 시리얼", ReadOnlyBox(moduleSerial));
            AddFieldRow("셀 수", ReadOnlyBox(stacked + " / " + slotCount));
            AddFieldRow("최대 전압 편차 (mV)", ReadOnlyBox(CellJudge.DevMv(maxVoltageDevMv).TrimStart('+')));
            AddFieldRow("최대 저항 편차 (mΩ)", ReadOnlyBox(CellJudge.Res(maxResistanceDevMohm)));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-", StringComparison.OrdinalIgnoreCase);
            _badge.Attach(this);   // 다이얼로그는 폼 자신이므로 생성자에서 붙인다

            _ok.Click += (s, e) => Confirm();
            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            SetFooter(cancel, _ok);   // 스캔이 Enter를 쓰므로 AcceptButton은 두지 않는다
            _note = SetFooterNote();
            Shown += (s, e) => _badge.Focus();
            _badge.Scanned += (s, e) => e.Accepted = OnBadgeScanned(e.Code);
            RefreshOk();
        }

        /// <summary>확정에 쓴 작업자 사원증(EMP-nnnnn).</summary>
        public string OperatorBadge { get { return _badge.Text; } }

        private static ApcTextBox ReadOnlyBox(string text)
        {
            return new ApcTextBox { Text = text, ReadOnly = true, TabStop = false };
        }

        private bool OnBadgeScanned(string code)
        {
            string trimmed = code.Trim();
            if (!BadgeFormat.IsMatch(trimmed))
            {
                // 스캔 피드백이 끝난 뒤 경고창(스캔 이벤트 안에서 모달을 열지 않는다)
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "사원증이 아닙니다 (EMP-nnnnn): " + trimmed)));
                return false;
            }
            RefreshOk();
            return true;
        }

        /// <summary>확정을 막는 첫 이유(없으면 빈 문자열). 선행 조건은 호출한 화면이 준 값으로만 판단한다.</summary>
        private string BlockReason()
        {
            if (_rejectedSlot > 0) return _rejectedSlot + "번 자리 거부 셀을 먼저 빼세요";
            if (_stacked < _slotCount) return _slotCount + "장이 다 쌓이지 않았습니다 (" + _stacked + " / " + _slotCount + ")";
            if (!BadgeFormat.IsMatch(_badge.Text)) return "작업자 사원증을 스캔하세요";
            return "";
        }

        private void RefreshOk()
        {
            string reason = BlockReason();
            _ok.Enabled = reason.Length == 0;
            _note.Text = reason;
            _note.ForeColor = _rejectedSlot > 0 || _stacked < _slotCount ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void Confirm()
        {
            if (BlockReason().Length > 0) return;
            if (!ApcDialog.Confirm(this, "모듈 " + _moduleSerial + " 적층을 확정합니다. 확정한 뒤에는 되돌릴 수 없습니다.", "확정", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
