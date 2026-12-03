using System;
using System.Windows.Forms;
using APC.UI.Controls;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 메인 화면: 위쪽 ApcTabStrip으로 세 화면(가류기 현황 · 그린타이어 투입 · 금형 교체 계획)을 바꾼다.
    /// 화면을 바꿀 때마다 그 화면이 데이터를 다시 읽는다. 데이터는 IMainViewSource에서만 받는다(기본: 샘플).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("타이어 가류 공정 운영")
        {
            var status = new CureStatusView(source, true);
            var load = new GreenTireLoadView(source, true);
            var plan = new MoldPlanView(source, true);
            var screens = new Control[] { status, load, plan };
            var reloads = new Action[] { status.Reload, load.Reload, plan.Reload };

            var host = new Panel { Dock = DockStyle.Fill };
            foreach (var c in screens)
            {
                c.Dock = DockStyle.Fill;
                c.Visible = false;
                host.Controls.Add(c);
            }
            var tabs = new ApcTabStrip();
            tabs.SetTabs("가류기 현황", "그린타이어 투입", "금형 교체 계획");
            tabs.Width = tabs.PreferredTabsWidth;   // Row 안에서는 폭을 직접 준다
            Body.Controls.Add(host);
            Body.Controls.Add(Row(tabs));

            EventHandler show = (s, e) =>
            {
                for (int i = 0; i < screens.Length; i++) screens[i].Visible = i == tabs.SelectedIndex;
                if (tabs.SelectedIndex >= 0) reloads[tabs.SelectedIndex]();
            };
            tabs.SelectedIndexChanged += show;
            show(tabs, EventArgs.Empty);
        }
    }
}
