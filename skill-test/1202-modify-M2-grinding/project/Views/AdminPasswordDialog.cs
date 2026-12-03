using System.Windows.Forms;
using APC.UI.Controls;

namespace GrindingBarcode.Views
{
    /// <summary>
    /// 관리자 확인 dialog. 시스템 설정에 들어가기 전, 설정 화면을 열 때마다 묻는다(숫자 4자리 공용 비밀번호).
    /// 확인은 부른 쪽이 한다: Password를 IMainViewSource.CheckAdminPassword에 넘긴다.
    /// </summary>
    internal sealed class AdminPasswordDialog : ApcForm
    {
        public const int Digits = 4;
        private readonly ApcTextBox _password = new ApcTextBox { UseSystemPasswordChar = true, MaxLength = Digits };

        public AdminPasswordDialog() : this("관리자 확인") { }

        public AdminPasswordDialog(string title)
        {
            SetupDialog(title, 400);
            AddFieldRow("비밀번호", _password);

            var ok = new ApcButton { Text = "확인", Variant = ApcButtonVariant.Primary };
            ok.Click += (s, e) =>
            {
                if (_password.Text.Length != Digits || !AllDigits(_password.Text))
                {
                    ApcDialog.Warn(this, "숫자 " + Digits + "자리를 입력하십시오.");
                    _password.SelectAll();
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, ok);
            AcceptButton = ok;   // 스캔이 오는 화면이 아니므로 Enter = 확인
            Shown += (s, e) => _password.Focus();
        }

        public string Password { get { return _password.Text; } }

        private static bool AllDigits(string text)
        {
            foreach (char c in text) if (c < '0' || c > '9') return false;
            return true;
        }
    }
}
