using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>재작업 승인: 반장 사원증(EMP-8…) 스캔 후 확정. 재작업 공정은 NG 난 공정부터 OP30까지(OP20 재작업이면 OP20 → OP30).</summary>
    internal sealed class ReworkApprovalDialog : ApcForm
    {
        private readonly ApcScanBox _supervisor = new ApcScanBox();
        private readonly ApcButton _approve = new ApcButton { Text = "승인", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public ReworkApprovalDialog() : this("CP2-261203-0121", "OP20", "토크 B1 하한 미달") { }

        public ReworkApprovalDialog(string serial, string process, string ngItem)
        {
            SetupDialog("재작업 승인", 560);

            var strip = new ApcInfoStrip();
            strip.SetItems("시리얼", "NG 공정", "재작업 순서");
            strip.SetValue("시리얼", serial); strip.SetValue("NG 공정", process + " " + ngItem); strip.SetValue("재작업 순서", Route(process));
            AddContent(strip);

            AddFieldRow("반장 사원증", _supervisor);
            _supervisor.Accepts = c => c.StartsWith("EMP-");
            _supervisor.Attach(this);
            _note = SetFooterNote("반장 사원증 필요");
            _approve.Enabled = false;
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _approve);

            _supervisor.Scanned += (s, e) =>
            {
                if (!Spec.IsSupervisor(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "반장 사원증이 아닙니다 · " + e.Code); return; }
                Supervisor = e.Code;
                _approve.Enabled = true;
                _note.Text = "";
            };
            _approve.Click += (s, e) =>
            {
                if (ApcDialog.Confirm(this, serial + " 재작업(" + Route(process) + ")을 승인할까요?", "승인", ApcButtonVariant.Primary)) DialogResult = DialogResult.OK;
            };
        }

        public string Supervisor { get; private set; }

        private static string Route(string process)
        {
            return process == "OP10" ? "OP10 → OP20 → OP30" : process == "OP20" ? "OP20 → OP30" : "OP30";
        }
    }
}
