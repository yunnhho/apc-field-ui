using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 가류 이상 보류 dialog: 가류기·타이어 L/R 바코드·이상 내용(읽기 전용) → 보류 사유 선택(빈 채로 시작) → 반장 사원증 스캔(EMP-9...).
    /// 남은 조건은 확정 버튼 옆에 모두 나열한다.
    /// </summary>
    internal sealed class FaultHoldDialog : ApcForm
    {
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcScanBox _chief = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _ok = new ApcButton { Text = "보류 확정", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _chiefOk;

        // 샘플: 사유·반장 사원증이 비어 확정이 막힌 상태
        public FaultHoldDialog() : this("CP-06", "GT-2255017-261203-0366", "GT-2255017-261203-0367", "온도 이탈 174 ℃ (상한 173)",
            new[] { "타이어 재검사", "금형 점검 필요", "온도·압력 센서 점검", "가류기 설비 점검", "기타(반장 판단)" }) { }

        public FaultHoldDialog(string pressName, string tireL, string tireR, string anomalyText, IEnumerable<string> reasons)
        {
            SetupDialog("가류 이상 보류", 640);

            AddContent(SectionTitle("이상 가류기"));
            AddFieldRow("가류기", ReadOnlyBox(pressName));
            AddFieldRow("타이어 L", ReadOnlyBox(tireL));
            AddFieldRow("타이어 R", ReadOnlyBox(tireR));
            AddFieldRow("이상 내용", ReadOnlyBox(anomalyText));
            AddContent(SectionTitle("보류"));
            foreach (var r in reasons) _reason.Items.Add(r);   // 선택은 비워 둔다 — 작업자가 정한다
            AddFieldRow("보류 사유", _reason);
            _chief.Accepts = c => c.StartsWith("EMP-");
            AddFieldRow("반장 사원증", _chief);

            _chief.Attach(this);
            _chief.Scanned += OnChiefScanned;
            _reason.SelectedIndexChanged += (s, e) => Recheck();

            _ok.Click += (s, e) => DialogResult = DialogResult.OK;
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _ok);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            _note = SetFooterNote("");
            Recheck();
        }

        public string Reason { get { return _reason.SelectedItem as string ?? ""; } }
        public string ChiefBadge { get { return _chief.Text; } }

        private static ApcTextBox ReadOnlyBox(string text) { return new ApcTextBox { ReadOnly = true, Text = text }; }

        private void OnChiefScanned(object sender, ScanEventArgs e)
        {
            _chiefOk = CureRules.IsChiefBadge(e.Code);
            e.Accepted = _chiefOk;
            if (!_chiefOk)
            {
                string message = CureRules.IsBadge(e.Code) ? "반장 사원증이 아닙니다 (EMP-9로 시작)." : "사원증 형식이 아닙니다 (EMP-숫자 5자리).";
                BeginInvoke(new Action(() => ApcDialog.Warn(this, message)));   // 스캔 처리가 끝난 뒤에 띄운다
            }
            Recheck();
        }

        private void Recheck()
        {
            var unmet = new List<string>();
            if (_reason.SelectedIndex < 0) unmet.Add("보류 사유 선택");
            if (!_chiefOk) unmet.Add("반장 사원증 스캔");
            _ok.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }
    }
}
