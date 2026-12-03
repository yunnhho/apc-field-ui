using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;
using ShipPalletCheck.Views;

namespace ShipPalletCheck
{
    /// <summary>
    /// 창. 화면 3개(출하 검수·팔레트 적재·출하 이력)를 맨 윗줄 탭으로 오간다.
    /// 화면은 이동할 때마다 새로 만들고(상태는 IMainViewSource에 있다) 이전 화면은 버린다.
    /// </summary>
    internal sealed class MainForm : ApcForm
    {
        private readonly IMainViewSource _source;
        private ShipScreen _current;

        public MainForm() : this(new SampleMainViewSource()) { }

        public MainForm(IMainViewSource source)
        {
            _source = source;
            float s = ApcTheme.Scale;
            TitleText = "출하 검수·팔레트 적재";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Navigate(ShipScreen.TabInspect);
        }

        private void Navigate(int tab)
        {
            ShipScreen next;
            if (tab == ShipScreen.TabPallet) next = new PalletView(_source);
            else if (tab == ShipScreen.TabHistory) next = new ShipHistoryView(_source);
            else next = new InspectView(_source);
            next.Dock = DockStyle.Fill;
            next.NavigateRequested += OnNavigateRequested;
            ShipScreen old = _current;
            _current = next;
            Controls.Add(next);
            next.BringToFront();
            if (old != null) { Controls.Remove(old); old.Dispose(); }
        }

        // 탭 클릭 이벤트 안에서 그 탭이 속한 화면을 버리지 않도록 이벤트가 끝난 뒤 바꾼다.
        private void OnNavigateRequested(int tab)
        {
            BeginInvoke((MethodInvoker)(() => Navigate(tab)));
        }
    }
}
