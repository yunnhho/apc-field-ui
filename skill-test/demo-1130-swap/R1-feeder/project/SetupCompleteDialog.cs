using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace SmtFeederVerify
{
    /// <summary>
    /// 셋업 완료 확인(반장 승인): 작업 지시·모델·슬롯 수를 읽기 전용으로 보여 주고 반장 사원증 스캔을 받는다.
    /// 사용 슬롯이 전부 OK가 아니면 완료할 수 없다 — 값은 호출한 화면이 주며 이 dialog에서 바꿀 수 없다.
    /// </summary>
    internal sealed class SetupCompleteDialog : ApcForm
    {
        private readonly int _used;
        private readonly int _ok;
        private readonly Func<string, bool> _isSupervisor;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcButton _confirm = new ApcButton { Text = "셋업 완료", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        // 샘플: 사용 16슬롯 중 11개 OK, 반장 스캔 전 — 완료 버튼이 막힌 상태
        public SetupCompleteDialog() : this("WO-261130-014", "MB-A720", 16, 11, 1, c => c == "EMP-90022" || c == "EMP-90114") { }

        public SetupCompleteDialog(string workOrder, string model, int used, int ok, int lowRemain, Func<string, bool> isSupervisor)
        {
            _used = used;
            _ok = ok;
            _isSupervisor = isSupervisor;
            SetupDialog("셋업 완료 확인", 640);

            var first = new ApcInfoStrip();
            first.SetItems("작업 지시", "모델", "사용 슬롯");
            first.SetValue("작업 지시", workOrder);
            first.SetValue("모델", model);
            first.SetValue("사용 슬롯", used.ToString());
            AddContent(first);

            var second = new ApcInfoStrip();
            second.SetItems("OK 슬롯", "잔량 경고");
            second.SetValue("OK 슬롯", ok.ToString());
            second.SetValue("잔량 경고", lowRemain.ToString());
            AddContent(second);

            AddFieldRow("반장 사원증", _badge);
            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;

            _confirm.Click += (s, e) => Complete();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // 스캔이 Enter를 쓰므로 AcceptButton 없음
            _note = SetFooterNote("");
            UpdateConfirm();
        }

        /// <summary>승인한 반장 사원증(OK로 닫힌 뒤).</summary>
        public string Supervisor { get; private set; }

        private string _rejectedBadge = "";   // 반장 권한이 없다고 조회된 마지막 사원증
        private string _acceptedBadge = "";

        private bool BadgeAccepted { get { return _acceptedBadge.Length > 0; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            bool granted = _isSupervisor(e.Code);   // MES 권한 조회
            _acceptedBadge = granted ? e.Code : "";
            _rejectedBadge = granted ? "" : e.Code;
            e.Accepted = granted;
            if (!granted) BeginInvoke(new Action(() => ApcDialog.Warn(this, "반장 권한이 없는 사원증입니다 · " + e.Code)));
            BeginInvoke(new Action(UpdateConfirm));
        }

        private void UpdateConfirm()
        {
            int pending = _used - _ok;
            string why = pending > 0 ? "OK가 아닌 슬롯 " + pending + "개 · 완료 불가"
                : _rejectedBadge.Length > 0 ? "반장 권한 없음 · " + _rejectedBadge
                : !BadgeAccepted ? "반장 사원증 스캔 필요"
                : "";
            _confirm.Enabled = why.Length == 0;
            _note.Text = why;
        }

        private void Complete()
        {
            if (!ApcDialog.Confirm(this, "셋업을 완료하고 생산 시작을 허가할까요?", "완료", ApcButtonVariant.Primary)) return;
            Supervisor = _acceptedBadge;
            DialogResult = DialogResult.OK;
        }
    }
}
