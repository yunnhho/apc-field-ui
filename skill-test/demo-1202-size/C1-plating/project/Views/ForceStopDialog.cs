using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 강제 종료(랙 조기 인출): 반장 사원증 스캔 + 사유(설비 이상/품질 이상/기타, 기타면 내용).
    /// 조건이 안 되면 [강제 종료]는 막히고 사유를 글로 보여 준다. 대상 조·랙·Lot은 호출한 화면이 준 값을 읽기 전용으로 보인다.
    /// </summary>
    internal sealed class ForceStopDialog : ApcForm
    {
        private const string OtherReason = "기타";
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private readonly Predicate<string> _isForeman;
        private readonly int _tankNumber;
        private readonly string _rackCode;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = 100, Enabled = false };
        private readonly ApcButton _confirm = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;
        private string _badgeCode = "";

        public ForceStopDialog() : this(SampleTank(), new SampleMainViewSource().IsForeman) { }

        public ForceStopDialog(TankInfo tank, Predicate<string> isForeman)
        {
            _isForeman = isForeman;
            _tankNumber = tank.Number;
            _rackCode = tank.RackCode;
            SetupDialog("강제 종료", 600);

            var strip = new ApcInfoStrip { Height = ApcTheme.Px(ApcLayout.FieldHeight) };
            strip.SetItems("도금조", "랙", "Lot");
            strip.SetValue("도금조", tank.Number + "조");
            strip.SetValue("랙", tank.RackCode);
            strip.SetValue("Lot", tank.Lots.Count == 0 ? "" : tank.Lots[0].Code + (tank.Lots.Count > 1 ? " 외 " + (tank.Lots.Count - 1) + "건" : ""));
            AddContent(strip);

            _reason.Items.AddRange(new object[] { "설비 이상", "품질 이상", OtherReason });
            _reason.SelectedIndex = -1;
            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Scanned += (s, e) => e.Accepted = AcceptBadge(e.Code);
            _badge.Attach(this);

            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("사유", _reason);
            AddFieldRow("내용 (기타일 때)", _detail);

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);

            _reason.SelectedIndexChanged += (s, e) => OnReasonChanged();
            _detail.TextChanged += (s, e) => ShowBlockReason();
            ShowBlockReason();
        }

        public string BadgeCode { get { return _badgeCode; } }
        public string Reason { get { return _reason.SelectedItem == null ? "" : (string)_reason.SelectedItem; } }
        public string Detail { get { return Reason == OtherReason ? _detail.Text.Trim() : ""; } }

        private static TankInfo SampleTank()
        {
            var src = new SampleMainViewSource();
            return src.GetTanks()[4];
        }

        private bool AcceptBadge(string code)
        {
            if (!BadgePattern.IsMatch(code))
            {
                WarnLater("사원증 형식이 아닙니다 · " + code);
                return false;
            }
            if (!_isForeman(code))
            {
                WarnLater("반장 사원증이 아닙니다 · " + code);
                return false;
            }
            _badgeCode = code;
            ShowBlockReason();
            return true;
        }

        private void WarnLater(string message)
        {
            BeginInvoke((Action)(() => ApcDialog.Warn(this, message)));
        }

        private void OnReasonChanged()
        {
            _detail.Enabled = Reason == OtherReason;
            if (!_detail.Enabled) _detail.Text = "";
            ShowBlockReason();
        }

        // 막을 이유를 한 곳에서 판단: 버튼과 안내 글이 같은 결과를 쓴다.
        private string BlockReason()
        {
            if (_badgeCode.Length == 0) return "반장 사원증 스캔 필요";
            if (Reason.Length == 0) return "사유 선택 필요";
            if (Reason == OtherReason && Detail.Length == 0) return "기타 사유 내용 입력 필요";
            return "";
        }

        private void ShowBlockReason()
        {
            string reason = BlockReason();
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, _tankNumber + "조 랙 " + _rackCode + "를 강제 종료할까요? 도금이 중단되고 되돌릴 수 없습니다.")) return;
            DialogResult = DialogResult.OK;
        }
    }
}
