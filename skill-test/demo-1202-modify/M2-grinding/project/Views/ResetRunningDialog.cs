using System;
using System.Windows.Forms;
using APC.UI.Controls;
using GrindingBarcode.Data;

namespace GrindingBarcode.Views
{
    /// <summary>
    /// 운전·정지 중 설비 초기화 dialog: 관리자 비밀번호(설정 창과 같은 숫자 4자리 공용) + 사유 선택(기타는 내용 입력).
    /// 사유·비밀번호가 갖춰지기 전에는 [초기화]가 막히고 이유를 버튼 옆 글로 보여 준다.
    /// 비밀번호 확인은 checkPassword(IMainViewSource.CheckAdminPassword)로 이 창 안에서 한다 — 틀리면 닫히지 않는다.
    /// 부른 쪽은 OK일 때 Reason을 IMainViewSource.ResetRunning에 넘긴다.
    /// </summary>
    internal sealed class ResetRunningDialog : ApcForm
    {
        private const string OtherReason = "기타";
        private const int OtherTextMax = 60;
        private static readonly string[] Reasons = { "LOT 오투입", "설비 이상", "작업 조건 변경", OtherReason };

        private readonly Func<string, bool> _checkPassword;
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _other = new ApcTextBox { MaxLength = OtherTextMax, Enabled = false };
        private readonly ApcTextBox _password = new ApcTextBox { UseSystemPasswordChar = true, MaxLength = AdminPasswordDialog.Digits };
        private readonly ApcButton _ok = new ApcButton { Text = "초기화", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;

        public ResetRunningDialog() : this("저속 연마기 ST-GR-01 (1열 1단)", "운전", "0:12 / 0:20", p => p == "1111") { }

        public ResetRunningDialog(string equipment, string stateText, string progressText, Func<string, bool> checkPassword)
        {
            _checkPassword = checkPassword;
            SetupDialog("운전 중 설비 초기화", 560);

            var info = new ApcInfoStrip();
            info.SetItems("설비", "상태", "현재 / 목표");
            info.SetValue("설비", equipment);
            info.SetValue("상태", stateText);
            info.SetValue("현재 / 목표", progressText);
            AddContent(info);

            _reason.Items.AddRange(Reasons);
            AddFieldRow("사유", _reason);
            AddFieldRow("기타 내용", _other);
            AddFieldRow("관리자 비밀번호", _password);

            _note = SetFooterNote("");
            _ok.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);
            _reason.SelectedIndexChanged += (s, e) => { _other.Enabled = IsOther; if (!IsOther) _other.Text = ""; UpdateConfirm(); };
            _other.TextChanged += (s, e) => UpdateConfirm();
            _password.TextChanged += (s, e) => UpdateConfirm();
            UpdateConfirm();
        }

        /// <summary>선택한 사유 글. 기타는 "기타 · 내용".</summary>
        public string Reason { get; private set; }

        private bool IsOther { get { return OtherReason.Equals(_reason.SelectedItem as string); } }

        private string BlockedReason()
        {
            if (_reason.SelectedIndex < 0) return "사유 선택 필요";
            if (IsOther && _other.Text.Trim().Length == 0) return "기타 내용 입력 필요";
            if (_password.Text.Length != AdminPasswordDialog.Digits) return "관리자 비밀번호 입력 필요";
            return "";
        }

        private void UpdateConfirm()
        {
            string blocked = BlockedReason();
            _ok.Enabled = blocked.Length == 0;
            _note.Text = blocked;
        }

        private void Confirm()
        {
            if (BlockedReason().Length > 0) return;
            if (!_checkPassword(_password.Text))
            {
                ApcDialog.Warn(this, "비밀번호가 틀렸습니다.");
                _password.Text = "";
                _password.Focus();
                return;
            }
            Reason = IsOther ? OtherReason + " · " + _other.Text.Trim() : (string)_reason.SelectedItem;
            DialogResult = DialogResult.OK;
        }
    }
}
