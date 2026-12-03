using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace BlisterPackOutput
{
    internal sealed class MainForm : ApcForm
    {
        public MainForm()
        {
            float s = ApcTheme.Scale;
            TitleText = "블리스터 포장 실적 · PKG-03";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Controls.Add(new Views.MainView());
        }
    }
}
