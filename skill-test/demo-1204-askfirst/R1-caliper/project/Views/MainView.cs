using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 메인 틀: 위쪽 한 줄에 화면 탭 7개 + 진행 중 작업지시 띠(번호·품번·지시/양품 수량), 아래에 선택한 화면.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터). 화면은 탭을 고를 때마다 새로 만들어 최신 값을 읽는다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly string[] Tabs = { "작업지시", "자재 투입", "OP10·OP20 조립", "OP30 누설 시험", "불량·재작업", "포장", "제품 이력 조회" };

        private readonly IMainViewSource _source;
        private readonly ApcTabStrip _tabs = new ApcTabStrip();
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly Panel _host = new Panel { Dock = DockStyle.Fill };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source, int startIndex = 0) : base("CaliperMES")
        {
            _source = source;
            _strip.SetItems("작업지시", "품번", "지시 수량", "양품 수량");
            ShowOrder();
            _strip.Dock = DockStyle.None;
            _strip.Width = _strip.PreferredWidth;
            _tabs.Dock = DockStyle.None;

            Body.Controls.Add(_host);
            Body.Controls.Add(Row(_tabs, _strip));

            _tabs.SelectedIndexChanged += (s, e) => ShowScreen(_tabs.SelectedIndex);
            _source.Changed += (s, e) => ShowOrder();
            _tabs.SetTabs(Tabs);
            _tabs.Width = _tabs.PreferredTabsWidth;
            if (startIndex > 0) _tabs.SelectedIndex = startIndex;
        }

        private void ShowOrder()
        {
            WorkOrderInfo w = _source.Current;
            _strip.SetValue("작업지시", w == null ? "" : w.No);
            _strip.SetValue("품번", w == null ? "" : w.Part);
            _strip.SetValue("지시 수량", w == null ? "" : Spec.Qty(w.Qty) + " EA");
            _strip.SetValue("양품 수량", w == null ? "" : Spec.Qty(_source.Progress().Good) + " EA");
        }

        private void ShowScreen(int index)
        {
            Control view = Create(index);
            view.Dock = DockStyle.Fill;
            _host.SuspendLayout();
            while (_host.Controls.Count > 0)
            {
                Control old = _host.Controls[0];
                _host.Controls.Remove(old);
                old.Dispose();
            }
            _host.Controls.Add(view);
            _host.ResumeLayout(true);
        }

        private Control Create(int index)
        {
            switch (index)
            {
                case 0: return new WorkOrderView(_source);
                case 1: return new MaterialView(_source);
                case 2: return new AssemblyView(_source);
                case 3: return new LeakView(_source);
                case 4: return new DefectView(_source);
                case 5: return new PackingView(_source);
                default: return new HistoryView(_source);
            }
        }
    }
}
