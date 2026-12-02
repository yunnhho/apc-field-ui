using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 모듈 적층 확정. 모듈 시리얼·셀 수·최대 편차는 읽기 전용(호출한 화면이 준다), 사원증은 스캔 전용.
    /// 12장 미만이거나 거부 셀이 남아 있으면 확정 버튼이 막히고 이유가 버튼 왼쪽에 나온다(이 dialog에서 풀 수 없다).
    /// </summary>
    internal sealed class ConfirmStackDialog : ApcForm
    {
        private static readonly Regex BadgeId = new Regex(@"^EMP-\d{5}$");

        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private readonly string _stackBlock;

        // 샘플: 7/12 + 거부 셀 남음(막힌 상태)
        public ConfirmStackDialog() : this("MD-261202-0057", 7, "+5.0", "0.05", true) { }

        public ConfirmStackDialog(string moduleSerial, int cellCount, string maxVoltageDevMv, string maxResistanceDev, bool hasReject)
        {
            SetupDialog("모듈 적층 확정", 760);

            var strip = new ApcInfoStrip();
            strip.SetItems("모듈 시리얼", "셀 수", "최대 전압 편차(mV)", "최대 저항 편차(mΩ)");
            strip.SetValue("모듈 시리얼", moduleSerial);
            strip.SetValue("셀 수", cellCount + "/" + StackSpec.SlotCount);
            strip.SetValue("최대 전압 편차(mV)", maxVoltageDevMv);
            strip.SetValue("최대 저항 편차(mΩ)", maxResistanceDev);
            AddContent(strip);

            _badge.Accepts = c => BadgeId.IsMatch(c);
            _badge.Attach(this);
            AddFieldRow("작업자 사원증", _badge);

            bool incomplete = cellCount < StackSpec.SlotCount;
            _stackBlock = (incomplete ? "적층 " + cellCount + "/" + StackSpec.SlotCount : "")
                + (incomplete && hasReject ? " · " : "")
                + (hasReject ? "거부 셀 빼기 필요" : "");

            _ok.Click += (s, e) => ConfirmStack(moduleSerial);
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            UpdateState();
            _badge.Scanned += OnBadgeScanned;   // 이벤트는 마지막에
        }

        public string OperatorBadge { get; private set; }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            e.Accepted = BadgeId.IsMatch(e.Code);
            UpdateState();
            if (!e.Accepted) BeginInvoke(new Action(() => ApcDialog.Warn(this, "사원증(EMP-nnnnn)이 아닙니다.")));
        }

        private void UpdateState()
        {
            string reason = _stackBlock.Length > 0 ? _stackBlock : (BadgeId.IsMatch(_badge.Text) ? "" : "사원증 스캔 필요");
            _ok.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void ConfirmStack(string moduleSerial)
        {
            if (!ApcDialog.Confirm(this, moduleSerial + " 적층을 확정합니다.", "확정", ApcButtonVariant.Primary)) return;
            OperatorBadge = _badge.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
