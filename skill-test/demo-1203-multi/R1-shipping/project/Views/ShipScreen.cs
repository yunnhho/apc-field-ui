using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;

namespace ShipPalletCheck.Views
{
    /// <summary>
    /// 세 화면의 공통 뼈대: 화면 이동 탭(맨 윗줄), 스캔 칸, 남은 시간 카드, 경고창.
    /// 화면은 이동할 때마다 새로 만든다(상태는 IMainViewSource가 들고 있다) — 숨겨진 화면의 스캔 칸이 스캔을 가로채지 않는다.
    /// </summary>
    internal abstract class ShipScreen : ApcTemplateView
    {
        public const int TabInspect = 0, TabPallet = 1, TabHistory = 2;
        private const int ScanWidth = 360;

        protected readonly IMainViewSource Source;
        protected readonly ApcTabStrip Tabs = new ApcTabStrip();
        protected readonly ApcScanBox ScanField;   // 조회 화면은 null

        /// <summary>탭을 눌러 다른 화면으로 가자는 요청(화면 번호). MainForm이 받는다.</summary>
        public event Action<int> NavigateRequested;

        protected ShipScreen(string title, IMainViewSource source, int tabIndex, bool withScan) : base(title)
        {
            Source = source;
            Tabs.SetTabs("출하 검수", "팔레트 적재·계량", "출하 이력");
            Tabs.SelectedIndex = tabIndex;
            Tabs.Width = Tabs.PreferredTabsWidth;
            if (withScan)
            {
                ScanField = new ApcScanBox { Width = S(ScanWidth) };
                ScanField.Scanned += OnScanned;
            }
            Tabs.SelectedIndexChanged += (s, e) => { var h = NavigateRequested; if (h != null) h(Tabs.SelectedIndex); };
        }

        /// <summary>스캔·동작 뒤 화면 값을 다시 읽어 그린다.</summary>
        protected abstract void Reload();

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null && ScanField != null) ScanField.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            ScanResult r = Source.Scan(e.Code);
            e.Accepted = r.Accepted;
            if (r.Accepted) ScanField.Clear();
            Reload();
            if (!r.Accepted) WarnAfterScan(r.Message);
        }

        /// <summary>스캔 피드백이 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        protected void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        protected static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        /// <summary>마감까지 남은 시간 카드. 30분 전부터 경고, 지나면 지연(작업은 막지 않는다).</summary>
        protected void ShowDeadline(ApcValueCard card, ShipOrder order)
        {
            if (order == null)
            {
                card.Title = "남은 시간"; card.Value = ""; card.Footer = ""; card.Status = StatusKind.Stop;
                return;
            }
            StatusKind status; bool late;
            card.Value = ShipRules.Remaining(Source.Now, order.DueTime, out status, out late);
            card.Title = late ? "마감 지연" : "남은 시간";
            card.Footer = "마감 " + order.DueTime.ToString("HH:mm");
            card.Status = status;
        }
    }
}
