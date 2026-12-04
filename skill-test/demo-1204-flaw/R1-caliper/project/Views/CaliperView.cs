using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 모든 화면의 공통 틀: 맨 위 줄에 화면 이동 탭 + 진행 중 작업지시(번호·품번·지시/양품 수량).
    /// 화면 이동은 탭에서 일어나고 MainForm이 화면을 바꿔 끼운다.
    /// </summary>
    internal abstract class CaliperView : ApcTemplateView
    {
        public static readonly string[] Screens = { "작업지시", "자재 투입", "조립", "누설 시험", "불량·재작업", "포장", "이력 조회" };

        private const int ApcIdWidth = 190;

        public event Action<int> Navigate;

        protected readonly IMainViewSource Source;
        private readonly List<ApcScanBox> _scans = new List<ApcScanBox>();

        protected CaliperView(string title, IMainViewSource source) : base(title) { Source = source; }

        /// <summary>맨 위 줄. 생성자 맨 끝에서 호출한다(Top 줄은 나중에 Add한 것이 위).</summary>
        protected void AddHeader(int screenIndex)
        {
            var tabs = new ApcTabStrip();
            tabs.SetTabs(Screens);
            tabs.SelectedIndex = screenIndex;
            tabs.Width = tabs.PreferredTabsWidth;
            var strip = new ApcInfoStrip { Dock = DockStyle.None };
            strip.SetItems("작업지시", "품번", "지시(EA)", "양품(EA)");
            var wo = Source.CurrentOrder;
            if (wo != null)
            {
                strip.SetValue("작업지시", wo.No);
                strip.SetValue("품번", wo.PartNo);
                strip.SetValue("지시(EA)", Judges.Qty(wo.Qty));
                strip.SetValue("양품(EA)", Judges.Qty(wo.Good));
            }
            strip.Width = strip.PreferredWidth;
            tabs.SelectedIndexChanged += (s, e) =>
            {
                if (tabs.SelectedIndex != screenIndex && Navigate != null) Navigate(tabs.SelectedIndex);
            };
            Body.Controls.Add(Row(tabs, strip));
        }

        protected ApcScanBox NewScan(int width, EventHandler<ScanEventArgs> onScanned)
        {
            var scan = new ApcScanBox { Width = S(width) };
            scan.Scanned += onScanned;
            _scans.Add(scan);
            return scan;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            foreach (var scan in _scans) scan.Attach(form);
        }

        /// <summary>스캔 처리(깜빡임)가 끝난 뒤 경고창. 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        protected void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        /// <summary>짧은 값 열뿐인 표: 램프 열 빼고 모두 Fill. longTextColumn이 있으면 그 열만 Fill·왼쪽 정렬.</summary>
        protected static ApcGrid NewGrid(string longTextColumn = null)
        {
            var grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
            grid.Tag = longTextColumn;
            return grid;
        }

        protected static void FinishColumns(ApcGrid grid)
        {
            string longName = grid.Tag as string;
            foreach (DataGridViewColumn c in grid.Columns)
            {
                if (c is ApcLampColumn || c is ApcIconColumn) continue;
                if (c.Name == "serial" || c.Name == "no" || c.Name == "scan" || c.Name == "lot" || c.Name == "eq") c.MinimumWidth = S(ApcIdWidth);   // 시리얼·지시번호·LOT는 잘리지 않게
                if (longName == null) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                else if (c.Name == longName)
                {
                    c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                    c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                }
            }
        }

        protected static Label ReasonCaption() { return Caption(""); }

        /// <summary>막힘 이유를 버튼 옆 글로. 열려 있으면 빈 글.</summary>
        protected static void ShowReason(Label label, Gate gate)
        {
            label.Text = gate.Allowed ? "" : gate.Reason;
        }

        protected static ApcValueCard Card(string title, string unit, string footer = "")
        {
            return new ApcValueCard { Title = title, Unit = unit, Footer = footer, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        /// <summary>행의 판정 글자를 상태색(굵게)으로. 값 칸 전용.</summary>
        protected static void MarkBad(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }
    }
}
