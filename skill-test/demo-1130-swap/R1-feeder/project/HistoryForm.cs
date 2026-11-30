using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify
{
    /// <summary>셋업 이력 조회 창(큰 표라 전체 화면으로 연다).</summary>
    internal sealed class HistoryForm : ApcForm
    {
        public HistoryForm() : this(new SampleMainViewSource()) { }

        public HistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "셋업 이력 조회";
            ShowLogo = false;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new Views.HistoryView(source));
        }
    }
}
