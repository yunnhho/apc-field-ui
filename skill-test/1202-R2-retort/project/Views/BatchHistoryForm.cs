using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>조회 창: 넓은 표가 열 이름을 줄바꿈하지 않도록 최대화로 연다.</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        public BatchHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new BatchHistoryView(source));
        }
    }
}
