using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>메인 화면: 위 탭(작업 시작 · 생산 진행 · 이력 조회)으로 세 화면을 바꾼다. 데이터는 IMainViewSource에서만 받는다.</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int StartTab = 0, ProductionTab = 1, HistoryTab = 2;

        private readonly ApcTabStrip _tabs = new ApcTabStrip();
        private readonly ScreenBase[] _screens;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("압착 공정 CR-05")
        {
            var start = new StartScreen(source);
            var production = new ProductionScreen(source);
            var history = new HistoryScreen(source);
            _screens = new ScreenBase[] { start, production, history };
            foreach (var screen in _screens) { screen.Dock = DockStyle.Fill; screen.Visible = false; }

            start.WorkStarted += (s, e) => { production.Reload(); _tabs.SelectedIndex = ProductionTab; };
            production.WorkEnded += (s, e) => { start.Reset(); _tabs.SelectedIndex = StartTab; };

            _tabs.SetTabs("작업 시작", "생산 진행", "이력 조회");

            // 도킹: Fill(화면) 먼저, 탭 줄은 위
            foreach (var screen in _screens) Body.Controls.Add(screen);
            Body.Controls.Add(Columns(_tabs.Height, new Control[] { _tabs }));
            _tabs.SelectedIndexChanged += (s, e) => ShowTab();
            _tabs.SelectedIndex = source.GetCurrent() == null ? StartTab : ProductionTab;
            ShowTab();
        }

        private void ShowTab()
        {
            for (int i = 0; i < _screens.Length; i++) _screens[i].Visible = i == _tabs.SelectedIndex;
            if (_tabs.SelectedIndex == ProductionTab) ((ProductionScreen)_screens[ProductionTab]).Reload();
        }
    }
}
