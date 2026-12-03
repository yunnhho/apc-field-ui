using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace TorqueSequence.Views
{
    /// <summary>
    /// 작업 중단 dialog. 부품 시리얼·완료 포인트 수는 읽기 전용, 반장 사원증 스캔(ScanOnly, EMP-9로 시작) + 사유 선택
    /// (기타면 내용 입력) 후 중단. 결과: SupervisorBadge · Reason(기타는 "기타: 내용") · DialogResult.OK.
    /// </summary>
    internal sealed class WorkAbortDialog : ApcForm
    {
        private static readonly string[] Reasons = { "부품 불량", "공구 이상", "자재 부족", "기타" };
        private const string OtherReason = "기타";
        private static readonly Regex SupervisorBadgePattern = new Regex(@"^EMP-9\d{4}$");

        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = 60, Enabled = false };
        private readonly ApcButton _confirm = new ApcButton { Text = "작업 중단", Variant = ApcButtonVariant.Danger };
        private readonly System.Windows.Forms.Label _note;

        public WorkAbortDialog() : this("HC-261127-0042", 3, 10) { }

        public WorkAbortDialog(string serial, int donePoints, int totalPoints)
        {
            SetupDialog("작업 중단", 600);

            var info = new ApcInfoStrip();
            info.SetItems("부품 시리얼", "완료 포인트(개)");
            info.SetValue("부품 시리얼", serial);
            info.SetValue("완료 포인트(개)", donePoints + " / " + totalPoints);

            AddContent(SectionTitle("중단할 부품"));
            AddContent(info);
            AddContent(SectionTitle("중단 승인"));
            _reason.Items.AddRange(Reasons);
            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("중단 사유", _reason);
            AddFieldRow("기타 내용", _detail);

            _note = SetFooterNote("");
            var cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
            SetFooter(cancel, _confirm);
            UpdateConfirm();

            // 이벤트는 구성이 끝난 뒤 마지막에 연결한다.
            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Scanned += OnBadgeScanned;
            _reason.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _detail.TextChanged += (s, e) => UpdateConfirm();
            _confirm.Click += OnConfirm;
        }

        public string SupervisorBadge { get { return _badge.Text; } }

        /// <summary>선택한 사유. 기타는 "기타: 입력 내용".</summary>
        public string Reason { get { return IsOther ? OtherReason + ": " + _detail.Text.Trim() : _reason.Text; } }

        private bool IsOther { get { return _reason.Text == OtherReason; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            e.Accepted = SupervisorBadgePattern.IsMatch(e.Code);
            if (!e.Accepted)
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "반장 사원증(EMP-9로 시작)을 스캔하세요.")));
            UpdateConfirm();
        }

        private void OnConfirm(object sender, System.EventArgs e)
        {
            if (!ApcDialog.Confirm(this, "이 부품의 체결을 중단할까요? 부품 결과는 \"중단\"으로 남습니다.")) return;
            DialogResult = DialogResult.OK;
        }

        private void UpdateConfirm()
        {
            bool badgeOk = SupervisorBadgePattern.IsMatch(_badge.Text);
            bool reasonOk = _reason.SelectedIndex >= 0;
            _detail.Enabled = IsOther;
            if (!IsOther && _detail.Text.Length > 0) _detail.Clear();
            bool detailOk = !IsOther || _detail.Text.Trim().Length > 0;
            _confirm.Enabled = badgeOk && reasonOk && detailOk;
            _note.Text = !badgeOk ? "반장 사원증 스캔 필요" : !reasonOk ? "사유 선택 필요" : !detailOk ? "기타 내용 입력 필요" : "";
        }
    }
}
