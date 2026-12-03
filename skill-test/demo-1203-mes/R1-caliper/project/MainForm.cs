using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Views;

namespace CaliperMES
{
    /// <summary>
    /// 화면 7개를 윗줄 탭(ApcTabStrip)으로 바꿔 보인다. 모든 화면이 맨 위에 진행 중 작업지시를 보인다.
    /// 화면 이동 방법은 업체 제안 항목이라 가장 단순한 탭 한 줄로 했다.
    /// </summary>
    internal sealed class MainForm : ApcForm
    {
        private static readonly string[] Names = { "작업지시", "자재 투입", "OP10·OP20 조립", "OP30 누설 시험", "불량·재작업", "포장", "제품 이력" };
        private readonly IMainViewSource _source;
        private readonly Panel _screenHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

        public MainForm() : this(new SampleMainViewSource()) { }

        public MainForm(IMainViewSource source)
        {
            _source = source;
            float s = ApcTheme.Scale;
            TitleText = "캘리퍼 조립 2라인";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)

            var tabs = new ApcTabStrip { Dock = DockStyle.Top };
            tabs.SetTabs(Names);
            var tabRow = new Panel
            {
                Dock = DockStyle.Top, BackColor = Color.Transparent,
                Height = ApcTheme.Px(ApcLayout.Pad + ApcLayout.FieldHeight + ApcLayout.RowGap),
                Padding = new Padding(ApcTheme.Px(ApcLayout.Pad), ApcTheme.Px(ApcLayout.Pad), ApcTheme.Px(ApcLayout.Pad), 0),
            };
            tabRow.Controls.Add(tabs);
            Controls.Add(_screenHost);
            Controls.Add(tabRow);
            tabs.SelectedIndexChanged += (o, e) => ShowScreen(tabs.SelectedIndex);
            ShowScreen(0);
        }

        private void ShowScreen(int index)
        {
            var old = _screenHost.Controls.Count > 0 ? _screenHost.Controls[0] : null;
            _screenHost.Controls.Clear();
            if (old != null) old.Dispose();
            Control view;
            switch (index)
            {
                case 1: view = new MaterialView(_source); break;
                case 2: view = new AssemblyView(_source); break;
                case 3: view = new LeakView(_source); break;
                case 4: view = new DefectView(_source); break;
                case 5: view = new PackView(_source); break;
                case 6: view = new LookupView(_source); break;
                default: view = new OrderView(_source); break;
            }
            view.Dock = DockStyle.Fill;
            _screenHost.Controls.Add(view);
        }
    }
}
