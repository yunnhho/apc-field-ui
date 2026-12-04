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
    /// 현장 PC 한 대의 메인 창. 화면 이동은 각 화면 맨 위 줄의 탭에서 일어나고, 이 창이 화면을 바꿔 끼운다.
    /// 창 제목은 지금 보는 화면 이름 한 줄(고객사·버전 없음).
    /// </summary>
    internal sealed class MainForm : ApcForm
    {
        private readonly IMainViewSource _source = new SampleMainViewSource();
        private CaliperView _current;

        public MainForm()
        {
            float s = ApcTheme.Scale;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;   // 현장 PC는 전체 화면으로 시작(Size는 창 모드로 돌아갈 때 크기)
            Show(0);
        }

        private void Show(int index)
        {
            CaliperView next = Create(index);
            next.Dock = DockStyle.Fill;
            next.Navigate += OnNavigate;
            Controls.Add(next);
            next.BringToFront();
            if (_current != null)
            {
                Controls.Remove(_current);
                _current.Dispose();
            }
            _current = next;
            TitleText = CaliperView.Screens[index];
        }

        // 탭 이벤트 안에서 그 탭을 가진 화면을 없애지 않도록 한 박자 뒤에 바꾼다.
        private void OnNavigate(int index)
        {
            BeginInvoke((MethodInvoker)(() => Show(index)));
        }

        private CaliperView Create(int index)
        {
            switch (index)
            {
                case 0: return new WorkOrderView(_source);
                case 1: return new MaterialView(_source);
                case 2: return new AssemblyView(_source);
                case 3: return new LeakView(_source);
                case 4: return new DefectView(_source);
                case 5: return new PackView(_source);
                default: return new HistoryView(_source);

            }
        }
    }
}
