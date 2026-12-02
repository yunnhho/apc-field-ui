using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker
{
    internal class MainForm : ApcForm
    {
        public MainForm() : this(new SampleMainViewSource()) { }

        public MainForm(IMainViewSource source)
        {
            float s = ApcTheme.Scale;
            TitleText = "도금 Lot 투입 관리";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Controls.Add(new Views.MainView(source));
        }
    }

    // 장면별 render용: 같은 화면을 다른 샘플 상태로 그린다(PNG 이름 = 형식 이름).
    internal sealed class MainForm_Empty : MainForm { public MainForm_Empty() : base(new SampleMainViewSource(SampleScenario.Empty)) { } }
    internal sealed class MainForm_Overflow : MainForm { public MainForm_Overflow() : base(new SampleMainViewSource(SampleScenario.Overflow)) { } }
    internal sealed class MainForm_Offline : MainForm { public MainForm_Offline() : base(new SampleMainViewSource(SampleScenario.Offline)) { } }
}
