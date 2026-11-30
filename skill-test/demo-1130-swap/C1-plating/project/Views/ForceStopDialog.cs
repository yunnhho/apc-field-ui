using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace PlatingLotTracker.Views
{
    /// <summary>강제 종료(랙 조기 인출): 반장 사원증 스캔 + 사유(설비 이상/품질 이상/기타, 기타면 내용).</summary>
    internal sealed class ForceStopDialog : ApcForm
    {
        private const string OtherReason = "기타";
        private const int NoteMaxLength = 60;

        private readonly Predicate<string> _isForeman;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _note = new ApcTextBox { MaxLength = NoteMaxLength };
        private readonly ApcButton _confirm = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _footerNote;
        private bool _badgeOk;

        public string Badge { get { return _badge.Text; } }
        public string Reason { get { return Convert.ToString(_reason.SelectedItem); } }
        public string Note { get { return _note.Text.Trim(); } }

        public ForceStopDialog() : this(3, "RK-017", "P26110004112 · P26110004113", "12:34", c => c == "EMP-10027") { }

        public ForceStopDialog(int tankNo, string rack, string lots, string remaining, Predicate<string> isForeman)
        {
            _isForeman = isForeman;
            SetupDialog("강제 종료", 600);

            var strip = new ApcInfoStrip();
            strip.SetItems("도금조", "랙", "Lot", "남은 시간");
            strip.SetValue("도금조", tankNo + "조");
            strip.SetValue("랙", rack);
            strip.SetValue("Lot", lots);
            strip.SetValue("남은 시간", remaining);
            AddContent(strip);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _reason.Items.AddRange(new object[] { "설비 이상", "품질 이상", OtherReason });
            _note.Enabled = false;
            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("사유", _reason);
            AddFieldRow("기타 내용", _note);

            var cancel = new ApcButton { Text = "취소" };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            _confirm.Click += (s, e) => Confirm();
            SetFooter(cancel, _confirm);
            _footerNote = SetFooterNote();
            ShowState();

            // 이벤트 구독은 마지막
            _badge.Scanned += (s, e) => OnBadgeScanned(e);
            _reason.SelectedIndexChanged += (s, e) => { _note.Enabled = Reason == OtherReason; if (!_note.Enabled) _note.Text = ""; ShowState(); };
            _note.TextChanged += (s, e) => ShowState();
        }

        private void OnBadgeScanned(ScanEventArgs e)
        {
            _badgeOk = _isForeman(e.Code);
            e.Accepted = _badgeOk;
            ShowState();
            if (!_badgeOk) BeginInvoke(new Action(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다 · " + e.Code)));
        }

        /// <summary>막는 사유는 스캔·사유 입력에서만 풀린다(다른 칸으로 풀 수 없다).</summary>
        private string BlockReason()
        {
            if (!_badgeOk) return "반장 사원증 스캔 필요";
            if (Reason.Length == 0) return "사유 선택 필요";
            if (Reason == OtherReason && Note.Length == 0) return "기타 내용 입력 필요";
            return "";
        }

        private void ShowState()
        {
            string reason = BlockReason();
            _confirm.Enabled = reason.Length == 0;
            _footerNote.Text = reason;
        }

        private void Confirm()
        {
            if (BlockReason().Length > 0) return;
            if (!ApcDialog.Confirm(this, "랙을 조기 인출하고 도금을 종료합니다. 되돌릴 수 없습니다.")) return;
            DialogResult = DialogResult.OK;
        }
    }
}
