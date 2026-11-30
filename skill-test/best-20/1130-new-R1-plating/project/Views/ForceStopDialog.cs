using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 작업 중 강제 종료(랙 조기 인출). 반장 사원증 스캔 + 사유 선택(기타는 내용 입력)이 갖춰져야 [강제 종료]가 켜진다.
    /// 대상 조·랙·Lot은 메인 화면이 넘기는 읽기 전용 값. 반장 여부는 호출자가 준 판정 함수(isForeman)로 정한다.
    /// 결과: ForemanEmpNo, Reason.
    /// </summary>
    internal sealed class ForceStopDialog : ApcForm
    {
        private const string OtherReason = "기타";
        private static readonly string[] Reasons = { "설비 이상", "품질 이상", OtherReason };

        private readonly Predicate<string> _isForeman;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _other = new ApcTextBox { MaxLength = 60 };
        private readonly ApcButton _stop = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;
        private string _foreman = "";

        // 샘플: 2조 작업 중, 아직 사원증을 스캔하지 않은(막힌) 상태
        public ForceStopDialog() : this(2, "RK-009", "P26110004075", 31 * 60 + 5, 45 * 60, c => c == "EMP-10231") { }

        public ForceStopDialog(int tankNo, string rack, string lots, int elapsedSec, int timerSec, Predicate<string> hasForemanAuthority)
        {
            _isForeman = hasForemanAuthority;
            SetupDialog("강제 종료", 640);

            var info = new ApcInfoStrip();
            info.SetItems("도금조", "랙", "Lot", "경과");
            info.SetValue("도금조", tankNo + "조");
            info.SetValue("랙", rack);
            info.SetValue("Lot", lots);
            info.SetValue("경과", TimeText(elapsedSec) + " / " + TimeText(timerSec));
            AddContent(info);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;
            _reason.Items.AddRange(Reasons);
            _reason.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _other.TextChanged += (s, e) => UpdateConfirm();

            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("사유", _reason);
            AddFieldRow("기타 사유", _other);

            _note = SetFooterNote();
            _stop.Click += (s, e) => Stop();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _stop);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            UpdateConfirm();
        }

        public string ForemanEmpNo { get; private set; }
        public string Reason { get; private set; }

        private static string TimeText(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            if (!PlatingRules.IsBadge(e.Code) || !_isForeman(e.Code))
            {
                e.Accepted = false;
                _foreman = "";
                BeginInvoke(new Action(() => ApcDialog.Warn(this, "반장 권한이 없는 사원증입니다. 반장 사원증을 스캔하세요.")));
            }
            else _foreman = e.Code;
            UpdateConfirm();
        }

        private string BlockReason()
        {
            if (_foreman.Length == 0) return "반장 사원증 스캔 필요";
            if (_reason.SelectedIndex < 0) return "사유 선택 필요";
            if (_reason.SelectedItem.ToString() == OtherReason && _other.Text.Trim().Length == 0) return "기타 사유 입력 필요";
            return "";
        }

        private void UpdateConfirm()
        {
            _other.Enabled = _reason.SelectedIndex >= 0 && _reason.SelectedItem.ToString() == OtherReason;
            string block = BlockReason();
            _stop.Enabled = block.Length == 0;
            _note.Text = block.Length == 0 ? "" : block + " · 강제 종료 불가";
        }

        private void Stop()
        {
            if (BlockReason().Length > 0) return;
            if (!ApcDialog.Confirm(this, "작업을 강제 종료하고 랙을 꺼냅니다. 되돌릴 수 없습니다.")) return;
            ForemanEmpNo = _foreman;
            Reason = _reason.SelectedItem.ToString() == OtherReason ? OtherReason + ": " + _other.Text.Trim() : _reason.SelectedItem.ToString();
            DialogResult = DialogResult.OK;
        }
    }
}
