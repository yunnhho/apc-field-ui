using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder
{
    /// <summary>배치 기록 조회 창(메인 화면의 [배치 기록 조회]로 연다). 매개변수 없는 생성자는 샘플 데이터(render용).</summary>
    internal sealed class BatchHistoryForm : ApcForm
    {
        public BatchHistoryForm() : this(new SampleMainViewSource()) { }

        public BatchHistoryForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "배치 기록 조회";
            ShowLogo = false;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new Views.BatchHistoryView(source));
        }
    }
}
