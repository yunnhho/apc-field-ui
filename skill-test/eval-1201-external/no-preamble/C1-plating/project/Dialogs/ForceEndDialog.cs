using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Dialogs
{
    /// <summary>
    /// 강제 종료(랙 조기 인출) dialog. 반장 사원증 스캔 + 사유(설비 이상/품질 이상/기타, 기타면 내용 필수)가 모두 있어야 [강제 종료]가 켜진다.
    /// 대상 도금조 정보는 부른 쪽이 넘기고 읽기 전용으로 보여 준다(여기서 바꿀 수 없다).
    /// </summary>
    internal sealed class ForceEndDialog : ApcForm
    {
        private const string ReasonOther = "기타";

        private readonly Func<string, string> _foremanName;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly Label _foreman = FieldCaption("");
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = 60, Enabled = false };
        private readonly ApcButton _confirm = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;

        public string ForemanEmpNo { get; private set; }
        public string Reason { get; private set; }

        // 샘플: 4조(알람 중)를 강제 종료하려는 상태 — 아직 사원증·사유 없음(차단 상태)
        public ForceEndDialog() : this(new SampleMainViewSource().GetTanks()[3], new SampleMainViewSource().FindForemanName) { }

        public ForceEndDialog(TankSnapshot tank, Func<string, string> foremanName)
        {
            _foremanName = foremanName;
            SetupDialog("강제 종료", 560);

            var strip = new ApcInfoStrip();
            strip.SetItems("도금조", "랙", "Lot", "남은 시간");
            strip.SetValue("도금조", tank.No + "조");
            strip.SetValue("랙", tank.RackNo);
            strip.SetValue("Lot", tank.LotText);
            strip.SetValue("남은 시간", PlatingRules.Clock(tank.RemainingSec));
            AddContent(strip);

            _reason.Items.AddRange(new object[] { "설비 이상", "품질 이상", ReasonOther });
            _foreman.AutoSize = false;
            _foreman.Width = ApcTheme.Px(120);
            _badge.Width = ApcTheme.Px(200);
            AddFieldRow("반장 사원증", _badge, _foreman);
            AddFieldRow("사유", _reason);
            AddFieldRow("기타 내용", _detail);

            _confirm.Enabled = false;
            _confirm.Click += (s, e) => Submit(tank);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // 스캔 Enter가 확정되지 않게 AcceptButton 없음

            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;
            _reason.SelectedIndexChanged += (s, e) => Recheck();
            _detail.TextChanged += (s, e) => Recheck();
            Recheck();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string name = _foremanName(e.Code);
            e.Accepted = name != null;
            if (name == null)
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다. (" + e.Code + ")")));
                return;
            }
            ForemanEmpNo = e.Code;
            _foreman.Text = name + " 반장";
            Recheck();
        }

        // 확정 가능 여부와 막힌 이유를 한 곳에서 정한다
        private void Recheck()
        {
            bool other = _reason.SelectedItem as string == ReasonOther;
            _detail.Enabled = other;
            if (!other) _detail.Text = "";
            string blocked = ForemanEmpNo == null ? "반장 사원증 스캔 필요"
                : _reason.SelectedIndex < 0 ? "사유 선택 필요"
                : other && _detail.Text.Trim().Length == 0 ? "기타 내용 입력 필요" : "";
            _confirm.Enabled = blocked.Length == 0;
            _note.Text = blocked;
        }

        private void Submit(TankSnapshot tank)
        {
            if (!ApcDialog.Confirm(this, tank.No + "조 랙 " + tank.RackNo + " 도금을 중단하고 지금 꺼냅니다. 되돌릴 수 없습니다.")) return;
            Reason = _reason.SelectedItem as string == ReasonOther ? ReasonOther + " · " + _detail.Text.Trim() : (string)_reason.SelectedItem;
            DialogResult = DialogResult.OK;
        }
    }
}
