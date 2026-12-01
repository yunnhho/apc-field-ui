using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회 창(조회 화면을 담는 큰 창). 메인 화면에서 ShowDialog로 연다.</summary>
    internal sealed class ResultHistoryForm : ApcForm
    {
        public ResultHistoryForm() : this(new SampleMainViewSource()) { }

        public ResultHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "도금 실적 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new ResultHistoryView(source));
        }
    }
}
