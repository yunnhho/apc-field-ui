using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회 창(메인 화면의 [실적 조회]로 연다). 화면 본체는 PlatingHistoryView.</summary>
    internal sealed class PlatingHistoryForm : ApcForm
    {
        public PlatingHistoryForm() : this(new SampleMainViewSource()) { }

        public PlatingHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "도금 실적 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new PlatingHistoryView(source));
        }
    }
}
