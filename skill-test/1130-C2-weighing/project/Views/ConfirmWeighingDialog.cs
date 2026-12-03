using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RubberWeighing.Data;

namespace RubberWeighing.Views
{
    /// <summary>
    /// 계량 확정 dialog. 원료·목표·허용 범위·실측·오차는 읽기 전용이고 입력은 사원증 스캔뿐이다.
    /// 실측이 허용 범위 밖이면 확정 버튼이 막히고 이유가 버튼 왼쪽에 나온다.
    /// </summary>
    internal sealed class ConfirmWeighingDialog : ApcForm
    {
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private readonly Material _material;
        private readonly decimal _actual;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _reason;

        // 샘플(render): 허용 범위 밖 · 사원증 미스캔 = 막힌 상태
        public ConfirmWeighingDialog() : this(new Material("오일", "OIL", 4.00m), 3.97m) { }

        public ConfirmWeighingDialog(Material material, decimal actual)
        {
            _material = material;
            _actual = actual;
            SetupDialog("계량 확정", 520);

            AddFieldRow("원료", ReadOnlyBox(material.Name));
            AddFieldRow("목표 (kg)", ReadOnlyBox(WeighingRules.Format(material.Target, material.Target)));
            AddFieldRow("허용 범위 (kg)", ReadOnlyBox(WeighingRules.RangeText(material.Target)));
            AddFieldRow("실측 (kg)", ReadOnlyBox(WeighingRules.Format(material.Target, actual)));
            AddFieldRow("오차 (%)", ReadOnlyBox(WeighingRules.ErrorText(material.Target, actual)));
            AddFieldRow("사원증", _badge);

            _reason = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);

            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Scanned += OnBadgeScanned;
            _confirm.Click += (s, e) => { if (CanConfirm()) DialogResult = DialogResult.OK; };
            UpdateConfirm();
        }

        /// <summary>스캔된 사원증 번호.</summary>
        public string Badge { get { return _badge.Text; } }

        private static ApcTextBox ReadOnlyBox(string text)
        {
            return new ApcTextBox { ReadOnly = true, Text = text };
        }

        private bool InRange { get { return WeighingRules.Judge(_material.Target, _actual) == Verdict.Ok; } }

        private bool CanConfirm()
        {
            return InRange && BadgePattern.IsMatch(_badge.Text);
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            bool valid = BadgePattern.IsMatch(e.Code);
            e.Accepted = valid;
            if (valid) _badge.Text = e.Code;
            else BeginInvoke(new MethodInvoker(() => ApcDialog.Warn(this, "사원증 형식이 아닙니다 · " + e.Code)));
            UpdateConfirm();
        }

        private void UpdateConfirm()
        {
            _confirm.Enabled = CanConfirm();
            if (!InRange)
            {
                Verdict v = WeighingRules.Judge(_material.Target, _actual);
                _reason.Text = (v == Verdict.Over ? "허용 상한 초과 · " : "허용 하한 미달 · ") + WeighingRules.Format(_material.Target, _actual) + " kg";
                _reason.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            }
            else if (!BadgePattern.IsMatch(_badge.Text))
            {
                _reason.Text = "사원증 스캔 필요";
                _reason.ForeColor = ApcTheme.C(ApcTheme.Current.Colors.Text);
            }
            else _reason.Text = "";
        }
    }
}
