using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RubberWeighing.Data;

namespace RubberWeighing.Views
{
    /// <summary>
    /// 계량 확정 dialog. 원료·목표·실측·오차는 호출자가 준 값을 읽기 전용으로 보인다(여기서 바꿀 수 없다).
    /// 실측이 허용 범위 밖이거나 사원증을 스캔하지 않으면 [확정]이 막힌다.
    /// </summary>
    internal sealed class WeighConfirmDialog : ApcForm
    {
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly WeighVerdict _verdict;

        // 샘플(render용): 오일 실측이 상한을 넘은 막힌 상태
        public WeighConfirmDialog() : this(new MaterialLine("OIL", "오일", 4.00m), 4.12m) { }

        public WeighConfirmDialog(MaterialLine line, decimal actual)
        {
            SetupDialog("계량 확정", 560);
            _verdict = WeighRules.Judge(line.Target, actual);

            AddFieldRow("현재 원료", ReadOnlyBox(line.Name));
            AddFieldRow("목표 (kg)", ReadOnlyBox(WeighRules.Weight(line.Target, line.Target)),
                FieldCaption("허용 " + WeighRules.Weight(line.Target, WeighRules.Low(line.Target)) + " ~ " + WeighRules.Weight(line.Target, WeighRules.High(line.Target))));
            AddFieldRow("실측 (kg)", ReadOnlyBox(WeighRules.Weight(line.Target, actual)));
            AddFieldRow("오차 (%)", ReadOnlyBox(WeighRules.Error(line.Target, actual)));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _badge.Scanned += (s, e) => OnBadge(e);

            _confirm.Click += (s, e) => { Badge = _badge.Text; DialogResult = DialogResult.OK; };
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote();
            UpdateConfirm();
        }

        /// <summary>확정에 쓴 사원증 번호(OK로 닫힌 뒤 읽는다).</summary>
        public string Badge { get; private set; }

        private void OnBadge(ScanEventArgs e)
        {
            if (!WeighRules.IsBadge(e.Code))
            {
                e.Accepted = false;
                string code = e.Code;
                BeginInvoke(new MethodInvoker(() => ApcDialog.Warn(this, "사원증이 아닙니다 · " + code)));
                return;
            }
            UpdateConfirm();
        }

        private void UpdateConfirm()
        {
            bool badgeOk = WeighRules.IsBadge(_badge.Text);
            string reason = _verdict == WeighVerdict.Over ? "허용 상한 초과 · 확정 불가"
                          : _verdict == WeighVerdict.Under ? "허용 하한 미만 · 확정 불가"
                          : !badgeOk ? "사원증 스캔 필요" : "";
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
            _note.ForeColor = _verdict == WeighVerdict.Within ? _note.ForeColor : ApcTheme.StatusText(StatusKind.Alarm);
        }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }
    }
}
