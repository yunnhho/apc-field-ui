using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// 셋업 완료 확인. 모델·사용 슬롯 수·OK 수는 부른 쪽이 주는 읽기 전용 값이다.
    /// 사용 슬롯이 전부 OK가 아니면 반장 사원증을 스캔해도 완료할 수 없다.
    /// </summary>
    internal sealed class SetupCompleteDialog : ApcForm
    {
        private readonly int _used, _ok;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "셋업 완료", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        // 샘플: 16슬롯 중 15개만 OK → 막힌 상태로 시작(render에 막은 이유가 보이게)
        public SetupCompleteDialog() : this("MB-A720", 16, 15) { }

        public SetupCompleteDialog(string model, int usedSlots, int okSlots)
        {
            _used = usedSlots;
            _ok = okSlots;
            SetupDialog("셋업 완료 확인", 520);

            AddFieldRow("모델", new ApcTextBox { ReadOnly = true, Text = model });
            AddFieldRow("사용 슬롯 수", new ApcTextBox { ReadOnly = true, Text = usedSlots.ToString() });
            AddFieldRow("OK 수", new ApcTextBox { ReadOnly = true, Text = okSlots.ToString() });
            AddFieldRow("반장 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-", System.StringComparison.Ordinal);
            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => { DialogResult = DialogResult.OK; };
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            UpdateState();
        }

        public string ForemanBadge { get { return _badge.Text; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            if (!FeederRules.IsForemanBadge(code))
            {
                e.Accepted = false;
                _badge.Text = code;
                UpdateState();
                return;
            }
            _badge.Text = code;
            UpdateState();
        }

        private void UpdateState()
        {
            bool allOk = _ok == _used;
            bool foreman = FeederRules.IsForemanBadge(_badge.Text);
            _confirm.Enabled = allOk && foreman;
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            _note.Text = !allOk ? "미완료 슬롯 " + (_used - _ok) + "개 · 완료 불가"
                : _badge.Text.Length == 0 ? "반장 사원증을 스캔하세요"
                : !foreman ? "반장 사원증이 아닙니다 · " + _badge.Text
                : "";
            if (allOk && _badge.Text.Length == 0) _note.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text);
        }
    }
}
