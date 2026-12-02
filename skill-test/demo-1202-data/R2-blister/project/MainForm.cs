using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;
using BlisterPackOutput.Views;

namespace BlisterPackOutput
{
    internal class MainForm : ApcForm
    {
        public MainForm() : this(SampleScene.Normal) { }

        protected MainForm(SampleScene scene)
        {
            float s = ApcTheme.Scale;
            TitleText = "PTP 포장 실적 · PKG-03";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Controls.Add(new MainView(new SampleMainViewSource(scene)));
        }
    }

    // render용 상태 화면 — 같은 메인 화면을 샘플 장면만 바꿔 그린다.
    internal sealed class MainForm_Empty : MainForm { public MainForm_Empty() : base(SampleScene.Empty) { } }
    internal sealed class MainForm_Overflow : MainForm { public MainForm_Overflow() : base(SampleScene.Overflow) { } }
    internal sealed class MainForm_Offline : MainForm { public MainForm_Offline() : base(SampleScene.Offline) { } }
}
