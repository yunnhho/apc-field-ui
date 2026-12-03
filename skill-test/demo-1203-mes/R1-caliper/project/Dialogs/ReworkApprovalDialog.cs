using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>재작업 승인: 반장 사원증(EMP-8…) 스캔 후 확정. 재작업은 해당 공정부터 다시 한다.</summary>
    internal sealed class ReworkApprovalDialog : MesDialog
    {
        private readonly ApcScanBox _supervisor;
        private readonly ApcButton _approve = Primary("승인");
        private readonly Label _note;

        public ReworkApprovalDialog() : this("CP2-261203-0127", "OP20") { }

        public ReworkApprovalDialog(string serial, string process)
        {
            SetupDialog("재작업 승인", 600);
            AddContent(Strip(new[] { "시리얼", "재작업 순서" }, new[] { serial, Route(process) }));

            AddContent(SectionTitle("반장 승인"));
            _supervisor = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _supervisor.Scanned += AcceptSupervisor;
            AddFieldRow("반장 사원증", _supervisor);

            SetFooter(NewCancel(), _approve);
            _note = SetFooterNote();
            _supervisor.TextChanged += (s, e) => UpdateState();
            _approve.Click += (s, e) => { DialogResult = DialogResult.OK; };
            UpdateState();
        }

        public string Supervisor { get { return _supervisor.Text; } }

        /// <summary>해당 공정부터 이후 공정까지.</summary>
        private static string Route(string process)
        {
            return process == "OP10" ? "OP10 → OP20 → OP30" : process == "OP20" ? "OP20 → OP30" : "OP30 재시험";
        }

        private void UpdateState()
        {
            bool ok = Rules.IsSupervisor(CodeOf(_supervisor));
            _approve.Enabled = ok;
            if (_note != null) _note.Text = ok ? "" : "반장 사원증 스캔 필요";
        }
    }
}
