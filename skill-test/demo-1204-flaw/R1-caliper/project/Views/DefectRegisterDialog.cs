using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 불량 등록: 불량 유형·처분은 빈 상태로 시작. 작업자 사원증 필수.
    /// 폐기는 반장 사원증으로 확정(요구사항서 3절: 폐기·재작업 모두 반장 승인), 재작업은 이어서 재작업 승인 dialog에서 반장이 확정한다.
    /// </summary>
    internal sealed class DefectRegisterDialog : ApcForm
    {
        private const string Scrap = "폐기", Rework = "재작업";
        private readonly DefectRow _defect;
        private readonly ApcComboBox _type = new ApcComboBox(), _disposition = new ApcComboBox();
        private readonly ApcScanBox _worker = new ApcScanBox(), _supervisor = new ApcScanBox();
        private readonly ApcTextBox _loss = new ApcTextBox { ReadOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "등록", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public DefectRegisterDialog() : this(new SampleMainViewSource().PendingDefects()[0]) { }

        public DefectRegisterDialog(DefectRow defect)
        {
            SetupDialog("불량 등록", 640);
            _defect = defect;

            var strip = new ApcInfoStrip();
            strip.SetItems("시리얼", "공정", "NG 항목", "측정값");
            strip.SetValue("시리얼", defect.Serial);
            strip.SetValue("공정", defect.Op);
            strip.SetValue("NG 항목", defect.Item);
            strip.SetValue("측정값", defect.Value);
            AddContent(strip);

            _type.Items.AddRange(new object[] { "압입 불량", "체결 불량", "누설", "외관", "기타" });
            _disposition.Items.AddRange(new object[] { Scrap, Rework });
            AddContent(SectionTitle("등록"));
            AddFieldRow("불량 유형", _type);
            AddFieldRow("처분", _disposition);
            AddFieldRow("작업자 사원증", _worker);
            AddFieldRow("반장 사원증 (폐기)", _supervisor);
            AddFieldRow("자재 손실", _loss);
            _supervisor.Enabled = false;

            _worker.Accepts = c => Judges.IsBadge(c) && !Judges.IsSupervisor(c);
            _supervisor.Accepts = Judges.IsSupervisor;
            _worker.Attach(this);
            _supervisor.Attach(this);
            _worker.Scanned += (s, e) => OnBadge(e, _worker, false);
            _supervisor.Scanned += (s, e) => OnBadge(e, _supervisor, true);
            _type.SelectedIndexChanged += (s, e) => ShowState();
            _disposition.SelectedIndexChanged += (s, e) => ShowState();

            _confirm.Click += (s, e) => Register();
            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            ShowState();
        }

        public string DefectType { get { return _type.SelectedItem as string; } }
        public string Disposition { get { return _disposition.SelectedItem as string; } }
        public string Worker { get; private set; }
        public string Supervisor { get; private set; }

        private void OnBadge(ScanEventArgs e, ApcScanBox box, bool supervisor)
        {
            string code = e.Code.Trim();
            bool ok = Judges.ValidBadge(code) && Judges.IsSupervisor(code) == supervisor;
            e.Accepted = ok;
            if (supervisor) Supervisor = ok ? code : null; else Worker = ok ? code : null;
            if (ok) box.Text = code;
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, (supervisor ? "반장 사원증이 아닙니다: " : "작업자 사원증이 아닙니다: ") + code)));
            ShowState();
        }

        private void ShowState()
        {
            bool scrap = Disposition == Scrap;
            _supervisor.Enabled = scrap;
            if (!scrap) { _supervisor.Text = ""; Supervisor = null; }
            _loss.Text = scrap ? "피스톤 1개 · 볼트 2개를 불량 손실로 기록" : "";
            string note = "";
            if (DefectType == null) note = "불량 유형 선택 전";
            if (Disposition == null) note += (note.Length > 0 ? " · " : "") + "처분 선택 전";
            if (Worker == null) note += (note.Length > 0 ? " · " : "") + "작업자 사원증 전";
            if (scrap && Supervisor == null) note += (note.Length > 0 ? " · " : "") + "반장 승인 전";
            _note.Text = note;
            _confirm.Enabled = note.Length == 0;
            _confirm.Text = Disposition == Rework ? "승인 요청" : "등록";
        }

        private void Register()
        {
            string msg = _defect.Serial + " " + DefectType + " · " + Disposition + (Disposition == Rework ? " 승인을 요청할까요?" : "로 확정할까요?");
            bool ok = Disposition == Scrap ? ApcDialog.Confirm(this, msg) : ApcDialog.Confirm(this, msg, "확인", ApcButtonVariant.Primary);
            if (ok) DialogResult = DialogResult.OK;
        }
    }
}
