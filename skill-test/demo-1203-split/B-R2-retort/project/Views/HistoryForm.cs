using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>배치 기록 조회 창(메인 화면에서 여는 큰 표 창).</summary>
    internal sealed class HistoryForm : ApcForm
    {
        public HistoryForm() : this(new SampleMainViewSource()) { }

        public HistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new HistoryView(source));
        }
    }
}
