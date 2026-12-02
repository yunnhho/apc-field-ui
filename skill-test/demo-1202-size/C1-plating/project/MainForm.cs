using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace PlatingLotTracker
{
    internal sealed class MainForm : ApcForm
    {
        public MainForm()
        {
            float s = ApcTheme.Scale;
            TitleText = "동도금 Lot 투입 관리";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1366 * s), (int)(768 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC(1366×768)는 전체 화면으로 시작(Size는 창 모드 크기)
            Controls.Add(new Views.MainView());
        }
    }
}
