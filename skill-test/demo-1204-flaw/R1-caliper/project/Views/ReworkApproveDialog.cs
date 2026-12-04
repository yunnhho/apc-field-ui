using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>재작업 승인: 반장 사원증(EMP-8…) 스캔 후 확정. 재작업 시작 공정은 불량 공정에서 정해져 읽기 전용으로 보인다.</summary>
    internal sealed class ReworkApproveDialog : ApcForm
    {
        private readonly ApcScanBox _badge = new ApcScanBox();
        private readonly Label _note;
        private readonly ApcButton _approve = new ApcButton { Text = "승인", Variant = ApcButtonVariant.Primary, Enabled = false };

        public ReworkApproveDialog() : this(new SampleMainViewSource().PendingDefects()[0], "체결 불량") { }

        public ReworkApproveDialog(DefectRow defect, string defectType)
        {
            SetupDialog("재작업 승인", 600);

            var strip = new ApcInfoStrip();
            strip.SetItems("시리얼", "불량 유형", "재작업 순서");
            strip.SetValue("시리얼", defect.Serial);
            strip.SetValue("불량 유형", defectType);
            strip.SetValue("재작업 순서", Flow(defect.Op));
            AddContent(strip);

            AddContent(SectionTitle("승인"));
            AddFieldRow("반장 사원증", _badge);
            _badge.Accepts = Judges.IsBadge;
            _badge.Attach(this);
            _badge.Scanned += OnBadge;

            _approve.Click += (s, e) =>
            {
                if (ApcDialog.Confirm(this, defect.Serial + " 재작업을 승인할까요?", "승인", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
            };
            _note = SetFooterNote("반장 사원증 전");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _approve);
        }

        public string Supervisor { get; private set; }

        private static string Flow(string op)
        {
            return op == "OP10" ? "OP10 → OP20 → OP30" : op == "OP20" ? "OP20 → OP30" : "OP30";
        }

        private void OnBadge(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            bool ok = Judges.ValidBadge(code) && Judges.IsSupervisor(code);
            e.Accepted = ok;
            Supervisor = ok ? code : null;
            _approve.Enabled = ok;
            _note.Text = ok ? "" : "반장 사원증 전";
            if (ok) _badge.Text = code;
            else BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "반장 사원증이 아닙니다: " + code)));
        }
    }
}
