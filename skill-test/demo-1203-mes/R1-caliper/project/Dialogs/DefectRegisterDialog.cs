using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>불량 등록: 불량 유형 + 처분(둘 다 빈 상태로 시작) + 작업자 사원증. 재작업 처분은 호출한 화면이 이어서 반장 승인 dialog를 연다.</summary>
    internal sealed class DefectRegisterDialog : MesDialog
    {
        private const string Discard = "폐기";
        private readonly DefectRecord _defect;
        private readonly ApcComboBox _type = ChoiceBox("압입 불량", "체결 불량", "누설", "외관", "기타");
        private readonly ApcComboBox _disposition = ChoiceBox(Discard, "재작업");
        private readonly ApcScanBox _worker;
        private readonly ApcButton _register = Primary("등록");
        private readonly Label _note;

        public DefectRegisterDialog() : this(new DefectRecord("CP2-261203-0139", "OP30", "누설량", "0.62 cc/min", new DateTime(2026, 12, 3, 10, 38, 44), "")) { }

        public DefectRegisterDialog(DefectRecord defect)
        {
            _defect = defect;
            SetupDialog("불량 등록", 640);

            string item = defect.Value.Length == 0 ? defect.Item : defect.Item + " " + defect.Value;
            AddContent(Strip(new[] { "시리얼", "공정", "NG 항목" }, new[] { defect.Serial, defect.Process, item }));

            AddContent(SectionTitle("불량 내용"));
            AddFieldRow("불량 유형", _type);
            AddFieldRow("처분", _disposition);

            AddContent(SectionTitle("작업자"));
            _worker = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _worker.Scanned += OnWorker;
            AddFieldRow("사원증 스캔", _worker);

            SetFooter(NewCancel(), _register);
            _note = SetFooterNote();
            _type.SelectedIndexChanged += (s, e) => UpdateState();
            _disposition.SelectedIndexChanged += (s, e) => UpdateState();
            _worker.TextChanged += (s, e) => UpdateState();
            _register.Click += (s, e) => Register();
            UpdateState();
        }

        public string DefectType { get { return Convert.ToString(_type.SelectedItem); } }
        public string Disposition { get { return Convert.ToString(_disposition.SelectedItem); } }

        private void OnWorker(object sender, ScanEventArgs e)
        {
            if (!Rules.IsBadge(e.Code)) { e.Accepted = false; WarnAfterScan("사원증 형식이 아닙니다 · " + e.Code); }
        }

        private void UpdateState()
        {
            string reason = Unmet(_type.SelectedIndex < 0 ? "불량 유형 선택" : "", _disposition.SelectedIndex < 0 ? "처분 선택" : "",
                Rules.IsBadge(CodeOf(_worker)) ? "" : "사원증 스캔");
            _register.Enabled = reason.Length == 0;
            if (_note != null) _note.Text = reason;
        }

        private void Register()
        {
            string message = Disposition == Discard
                ? _defect.Serial + "를 폐기로 등록할까요? 사용 자재(피스톤·볼트)가 불량 손실로 기록됩니다."
                : _defect.Serial + "를 재작업으로 등록할까요? 다음 단계에서 반장 승인이 필요합니다.";
            if (ApcDialog.Confirm(this, message, "등록", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
        }
    }
}
