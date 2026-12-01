using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 강제 종료(랙 조기 인출) dialog. 반장 사원증 스캔(스캔만 가능) + 사유 선택, 기타면 내용 입력.
    /// 확인 버튼은 사원증 확인·사유·내용이 갖춰질 때까지 막히고 그 이유를 버튼 옆에 보여 준다.
    /// 반장 여부는 호출한 화면이 데이터 인터페이스로 넘긴 함수(findForeman)가 답한다 — 이 dialog에서 바꿀 수 없다.
    /// </summary>
    internal sealed class ForceEndDialog : ApcForm
    {
        private const string ReasonEquipment = "설비 이상", ReasonQuality = "품질 이상", ReasonOther = "기타";
        private static readonly Regex BadgeCode = new Regex(@"^EMP-\d{5}$");

        private readonly Func<string, string> _findForeman;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcTextBox _detail = new ApcTextBox { MaxLength = 100, Enabled = false };
        private readonly ApcTextBox _foreman = new ApcTextBox { ReadOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;
        private string _badgeId = "";
        private readonly int _tank;

        // 샘플: 사원증 스캔 전(막힌 상태)
        public ForceEndDialog() : this(3, "RK-044", new[] { "P26110004088" }, b => b == "EMP-00417" ? "이정호 반장" : null) { }

        public ForceEndDialog(int tank, string rack, string[] lotNos, Func<string, string> findForeman)
        {
            _tank = tank;
            _findForeman = findForeman;
            SetupDialog("강제 종료 · " + tank + "조", 640);

            var strip = new ApcInfoStrip { Height = ApcTheme.Px(ApcLayout.FieldHeight) };
            strip.SetItems("도금조", "랙", "Lot");
            strip.SetValue("도금조", tank + "조");
            strip.SetValue("랙", rack);
            strip.SetValue("Lot", string.Join(" · ", lotNos));
            AddContent(strip);

            AddFieldRow("반장 사원증", _badge);
            AddFieldRow("확인된 반장", _foreman);
            _reason.Items.AddRange(new object[] { ReasonEquipment, ReasonQuality, ReasonOther });
            _reason.SelectedIndex = -1;
            AddFieldRow("사유", _reason);
            AddFieldRow("내용 (기타)", _detail);

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음

            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;
            _reason.SelectedIndexChanged += (s, e) => { _detail.Enabled = SelectedReason == ReasonOther; if (!_detail.Enabled) _detail.Text = ""; ShowState(); };
            _detail.TextChanged += (s, e) => ShowState();
            ShowState();
        }

        public string BadgeId { get; private set; }
        public string Reason { get; private set; }
        public string Detail { get; private set; }

        private string SelectedReason { get { return _reason.SelectedItem as string ?? ""; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string name = BadgeCode.IsMatch(e.Code) ? _findForeman(e.Code) : null;
            if (name == null)
            {
                e.Accepted = false;
                _badgeId = ""; _foreman.Text = "";
                string msg = BadgeCode.IsMatch(e.Code) ? "반장 사원증이 아닙니다: " + e.Code : "사원증 바코드(EMP-nnnnn)가 아닙니다: " + e.Code;
                BeginInvoke(new Action(() => { ApcDialog.Warn(this, msg); ShowState(); }));
                return;
            }
            _badgeId = e.Code; _foreman.Text = name;
            ShowState();
        }

        // 막힘 사유를 첫 항목 하나로. 사원증은 스캔으로만 채워지므로 화면에서 풀 수 없다.
        private string BlockReason()
        {
            if (_badgeId.Length == 0) return "반장 사원증 스캔 필요";
            if (SelectedReason.Length == 0) return "사유 선택 필요";
            if (SelectedReason == ReasonOther && _detail.Text.Trim().Length == 0) return "기타 사유 내용 입력 필요";
            return "";
        }

        private void ShowState()
        {
            string block = BlockReason();
            _confirm.Enabled = block.Length == 0;
            _note.Text = block;
        }

        private void Confirm()
        {
            if (BlockReason().Length > 0) { ApcDialog.Warn(this, BlockReason()); return; }
            if (!ApcDialog.Confirm(this, _tank + "조 랙을 조기 인출합니다. 도금이 중단되며 되돌릴 수 없습니다. 강제 종료할까요?")) return;
            BadgeId = _badgeId;
            Reason = SelectedReason;
            Detail = SelectedReason == ReasonOther ? _detail.Text.Trim() : "";
            DialogResult = DialogResult.OK;
        }
    }
}
