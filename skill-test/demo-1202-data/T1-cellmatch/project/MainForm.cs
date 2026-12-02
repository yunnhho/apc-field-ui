using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack
{
    internal class MainForm : ApcForm
    {
        public MainForm() : this(new SampleMainViewSource()) { }

        protected MainForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "셀 매칭 적층";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Controls.Add(new Views.MainView(source));
        }
    }

    // render용 장면(근무 시작 직후 / 넘침 / 통신 끊김). 실제 실행에는 쓰이지 않는다.
    internal sealed class MainForm_Empty : MainForm
    {
        public MainForm_Empty() : base(new SampleMainViewSource(SampleScene.Empty)) { }
    }

    internal sealed class MainForm_Overflow : MainForm
    {
        public MainForm_Overflow() : base(new SampleMainViewSource(SampleScene.Overflow)) { }
    }

    internal sealed class MainForm_Offline : MainForm
    {
        public MainForm_Offline() : base(new SampleMainViewSource(SampleScene.Offline)) { }
    }
}
