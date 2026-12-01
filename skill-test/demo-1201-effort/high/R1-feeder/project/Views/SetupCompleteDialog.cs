using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// 셋업 완료 확인 dialog(반장 승인). 작업 지시·모델·슬롯 수는 호출한 화면이 준 값을 읽기 전용으로 보여 주고,
    /// 사용 슬롯이 전부 OK가 아니거나 반장 사원증을 스캔하기 전에는 완료 버튼이 막힌다.
    /// </summary>
    internal sealed class SetupCompleteDialog : ApcForm
    {
        // 반장 구분: MES 권한 조회(IMainViewSource.IsSupervisor). 번호 대역으로 가정하지 않는다.
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcButton _confirm = new ApcButton { Text = "완료", Variant = ApcButtonVariant.Primary, Enabled = false };
        private readonly Label _note;
        private readonly int _missingSlots;
        private readonly IMainViewSource _source;
        private string _badgeError = "";   // 직전 스캔을 거부한 이유(승인되면 지운다)
        private string _acceptedBadge = "";   // 거부된 코드는 입력칸에 남으므로 승인된 값을 따로 둔다

        // 샘플: 사용 슬롯은 모두 OK, 반장 사원증은 아직 스캔 전 → 완료 버튼이 막힌 상태
        public SetupCompleteDialog() : this("WO-261201-014", "MB-A720", 16, 16, 1, new SampleMainViewSource()) { }

        public SetupCompleteDialog(string workOrder, string model, int usedSlots, int okSlots, int lowQtySlots, IMainViewSource source)
        {
            _source = source;
            _missingSlots = usedSlots - okSlots;
            SetupDialog("셋업 완료 확인", 760);

            var order = new ApcInfoStrip();
            order.SetItems("작업 지시", "모델", "사용 슬롯(개)");
            order.SetValue("작업 지시", workOrder);
            order.SetValue("모델", model);
            order.SetValue("사용 슬롯(개)", usedSlots.ToString());
            AddContent(order);

            var result = new ApcInfoStrip();
            result.SetItems("OK(개)", "잔량 경고(개)");
            result.SetValue("OK(개)", okSlots.ToString());
            result.SetValue("잔량 경고(개)", lowQtySlots.ToString());
            AddContent(result);

            AddFieldRow("반장 사원증", _badge);

            _confirm.Click += (s, e) => Complete();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");

            _badge.Attach(this);
            _badge.Scanned += (s, e) => e.Accepted = OnBadge(e.Code);
            UpdateState();
        }

        /// <summary>승인한 반장 사원증(완료했을 때만).</summary>
        public string Supervisor { get; private set; }

        private bool OnBadge(string code)
        {
            _acceptedBadge = "";
            _badgeError = !BadgePattern.IsMatch(code) ? "사원증이 아닙니다 · " + code
                : !_source.IsSupervisor(code) ? "반장 권한이 없는 사원증 · " + code : "";
            if (_badgeError.Length > 0)
            {
                UpdateState();
                string message = _badgeError;
                BeginInvoke(new Action(() => ApcDialog.Warn(this, message)));
                return false;
            }
            _acceptedBadge = code;
            UpdateState();
            return true;
        }

        private void UpdateState()
        {
            string reason = _missingSlots > 0 ? "슬롯 " + _missingSlots + "개 미완료 · 완료 불가"
                : _badgeError.Length > 0 ? _badgeError + " · 완료 불가"
                : _acceptedBadge.Length == 0 ? "반장 사원증 스캔 필요" : "";
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
            // 알람 사유(권한 없음)만 빨간 글자, 그 밖의 사유는 기본 글자색
            _note.ForeColor = _badgeError.Length > 0 && _missingSlots == 0 ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void Complete()
        {
            if (!_confirm.Enabled) return;
            if (!ApcDialog.Confirm(this, "셋업을 완료하고 생산 시작을 허가합니다.", "완료", ApcButtonVariant.Primary)) return;
            Supervisor = _acceptedBadge;
            DialogResult = DialogResult.OK;
        }
    }
}
