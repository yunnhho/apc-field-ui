using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 강제 종료(랙 조기 인출): 반장 사원증 스캔 + 사유(설비 이상/품질 이상/기타, 기타면 내용 입력).
    /// 조건이 모자라면 [강제 종료]가 막히고 이유가 버튼 왼쪽에 보인다. 처음(샘플)은 막힌 상태.
    /// </summary>
    internal sealed class ForceEndDialog : ApcForm
    {
        private static readonly string[] Reasons = { "설비 이상", "품질 이상", "기타" };
        private const int OtherIndex = 2;

        private readonly Predicate<string> _isForeman;
        private readonly int _tankNo;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = 60, Enabled = false };
        private readonly ApcButton _confirm = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;
        private string _badgeCode;

        public ForceEndDialog() : this(5, "RK-015", "P26110004072 외 1", "25:30", c => c == "EMP-10234") { }

        public ForceEndDialog(int tankNo, string rack, string lots, string remaining, Predicate<string> isForeman)
        {
            _tankNo = tankNo;
            _isForeman = isForeman;
            SetupDialog("강제 종료", 620);

            var strip = new ApcInfoStrip();
            strip.SetItems("도금조", "랙", "Lot", "남은 시간");
            strip.SetValue("도금조", tankNo + "조");
            strip.SetValue("랙", rack);
            strip.SetValue("Lot", lots);
            strip.SetValue("남은 시간", remaining);
            AddContent(strip);

            _reason.Items.AddRange(Reasons);
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("사유", _reason);
            AddFieldRow("기타 내용", _detail);

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Submit();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter 기본 버튼 없음(스캔 Enter로 종료되지 않게)
            UpdateConfirm();

            // 이벤트는 모두 만든 뒤에
            _badge.Scanned += OnBadgeScanned;
            _reason.SelectedIndexChanged += (s, e) => { _detail.Enabled = _reason.SelectedIndex == OtherIndex; UpdateConfirm(); };
            _detail.TextChanged += (s, e) => UpdateConfirm();
        }

        public string Badge { get { return _badgeCode; } }
        public string Reason { get { return _reason.SelectedIndex < 0 ? "" : Reasons[_reason.SelectedIndex]; } }
        public string Detail { get { return _reason.SelectedIndex == OtherIndex ? _detail.Text.Trim() : ""; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            _badgeCode = null;
            bool ok = _isForeman(e.Code);
            e.Accepted = ok;
            if (ok) _badgeCode = e.Code;
            else BeginInvoke(new Action(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다 · " + e.Code)));
            UpdateConfirm();
        }

        // 막는 이유 한 줄. 없으면 null.
        private string BlockReason()
        {
            if (_badgeCode == null) return "반장 사원증 스캔 필요";
            if (_reason.SelectedIndex < 0) return "사유 선택 필요";
            if (_reason.SelectedIndex == OtherIndex && _detail.Text.Trim().Length == 0) return "기타 내용 입력 필요";
            return null;
        }

        private void UpdateConfirm()
        {
            string why = BlockReason();
            _confirm.Enabled = why == null;
            _note.Text = why ?? "";
        }

        private void Submit()
        {
            if (BlockReason() != null) return;
            if (!ApcDialog.Confirm(this, _tankNo + "조 랙을 강제 종료할까요? 되돌릴 수 없습니다.")) return;
            DialogResult = DialogResult.OK;
        }
    }
}
