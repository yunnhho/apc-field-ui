using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 강제 종료(랙 조기 인출) dialog. 반장 사원증 스캔 + 사유 선택(기타면 내용 입력) 뒤에만 [강제 종료]가 풀린다.
    /// 도금조·랙·Lot은 메인 화면에서 넘겨받아 읽기 전용으로만 보인다. 매개변수 없는 생성자는 render용 샘플(막힌 상태로 시작).
    /// </summary>
    internal sealed class ForceEndDialog : ApcForm
    {
        private const string OtherReason = "기타";
        private const int DetailMaxLength = 100;

        private readonly int _tankNo;
        private readonly string _rack;
        private readonly Func<string, bool> _isForeman;
        private readonly ApcScanBox _badgeBox = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _reasonBox = new ApcComboBox();
        private readonly ApcTextBox _detailBox = new ApcTextBox { MaxLength = DetailMaxLength, Enabled = false };
        private readonly ApcButton _confirmButton = new ApcButton { Text = "강제 종료", Variant = ApcButtonVariant.Danger };
        private readonly Label _note;
        private string _badge = "";

        public ForceEndDialog() : this(5, "RK-031", "P26110004142 외 1", "36:50", new SampleMainViewSource().IsForeman) { }

        public ForceEndDialog(int tankNo, string rack, string lotText, string remainText, Func<string, bool> isForeman)
        {
            _tankNo = tankNo; _rack = rack; _isForeman = isForeman;
            SetupDialog("강제 종료 · " + tankNo + "조", 680);

            var strip = new ApcInfoStrip();
            strip.SetItems("도금조", "랙", "Lot No.", "남은 시간");
            strip.SetValue("도금조", tankNo + "조");
            strip.SetValue("랙", rack);
            strip.SetValue("Lot No.", lotText);
            strip.SetValue("남은 시간", remainText);
            AddContent(strip);

            _reasonBox.Items.AddRange(new object[] { "설비 이상", "품질 이상", OtherReason });
            _reasonBox.SelectedIndex = -1;
            _badgeBox.Accepts = c => PlatingRules.IsBadgeCode(c);
            _badgeBox.Attach(this);

            AddContent(SectionTitle("랙 조기 인출 확인"));
            AddFieldRow("반장 사원증", _badgeBox);
            AddFieldRow("사유", _reasonBox);
            AddFieldRow("기타 내용", _detailBox);

            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirmButton);   // Esc = 취소. Enter 기본 버튼 없음(스캔 Enter로 확정되지 않게)
            UpdateState();

            // 이벤트는 컨트롤을 다 만든 뒤 마지막에 연결
            _badgeBox.Scanned += OnBadgeScanned;
            _reasonBox.SelectedIndexChanged += (s, e) => { _detailBox.Enabled = IsOtherSelected(); UpdateState(); };
            _detailBox.TextChanged += (s, e) => UpdateState();
            _confirmButton.Click += (s, e) => Confirm();
        }

        public string Badge { get; private set; }
        public string Reason { get; private set; }
        public string Detail { get; private set; }

        private bool IsOtherSelected() { return (_reasonBox.SelectedItem as string) == OtherReason; }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string problem = !PlatingRules.IsBadgeCode(e.Code) ? "사원증 바코드가 아닙니다 · " + e.Code
                : !_isForeman(e.Code) ? "반장 사원증이 아닙니다 · " + e.Code : null;
            _badge = problem == null ? e.Code : "";   // 거부하면 이전에 받은 사원증도 무효(칸에는 거부한 코드가 보인다)
            e.Accepted = problem == null;
            if (problem != null) BeginInvoke(new Action(() => ApcDialog.Warn(this, problem)));
            UpdateState();
        }

        // 막는 이유는 버튼 왼쪽에 글로 보인다. 확정 조건은 이 함수 하나로만 정한다.
        private void UpdateState()
        {
            string reason = _badge.Length == 0 ? "반장 사원증 스캔 필요"
                : _reasonBox.SelectedIndex < 0 ? "사유 선택 필요"
                : IsOtherSelected() && _detailBox.Text.Trim().Length == 0 ? "기타 내용 입력 필요" : "";
            _confirmButton.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Confirm()
        {
            if (!_confirmButton.Enabled) return;
            if (!ApcDialog.Confirm(this, _tankNo + "조 랙 " + _rack + "을(를) 지금 꺼냅니다. 도금이 중단되며 되돌릴 수 없습니다.")) return;
            Badge = _badge;
            Reason = (string)_reasonBox.SelectedItem;
            Detail = IsOtherSelected() ? _detailBox.Text.Trim() : "";
            DialogResult = DialogResult.OK;
        }
    }
}
