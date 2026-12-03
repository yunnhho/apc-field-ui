using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 모든 화면의 공통 틀: 맨 위 줄에 진행 중 작업지시(번호·품번·지시/양품), 스캔 칸 attach, 표·카드 공통 도우미.
    /// 화면은 Fill → 아래 줄부터 위 줄 순으로 Body에 Add한 뒤 마지막에 AddOrderHeader()를 부른다.
    /// </summary>
    internal abstract class MesView : ApcTemplateView
    {
        protected readonly IMainViewSource Source;
        private readonly List<ApcScanBox> _scans = new List<ApcScanBox>();

        protected MesView(string title, IMainViewSource source) : base(title)
        {
            Source = source;
        }

        protected void AddOrderHeader()
        {
            var order = Source.CurrentOrder();
            var strip = new ApcInfoStrip { Dock = DockStyle.Fill };
            strip.SetItems("진행 작업지시", "품번", "지시", "양품");
            if (order != null)
            {
                strip.SetValue("진행 작업지시", order.Id);
                strip.SetValue("품번", order.PartNo + " · " + order.PartName);
                strip.SetValue("지시", Rules.Count(order.Qty) + " EA");
                strip.SetValue("양품", Rules.Count(Source.Progress().Good) + " EA");
            }
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { strip }));
        }

        protected ApcScanBox NewScan(int width)
        {
            var scan = new ApcScanBox { Width = S(width) };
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

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        protected void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        protected static ApcGrid NewGrid()
        {
            return new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        }

        /// <summary>짧은 값 열뿐이면 남는 폭을 고르게 나눈다(램프 열 제외). 긴 글 열이 있으면 그 열만 Fill을 따로 준다.</summary>
        protected static void FillShortColumns(ApcGrid grid)
        {
            foreach (DataGridViewColumn c in grid.Columns)
                if (!(c is ApcLampColumn) && !(c is ApcIconColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        protected static ApcValueCard Card(string title, string unit, string footer)
        {
            return new ApcValueCard { Title = title, Unit = unit, Footer = footer, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        /// <summary>하루 집계 카드: 테두리·램프 없이 글자색만(NG 건수 > 0).</summary>
        protected static void ShowCount(ApcValueCard card, int count, bool alarmWhenPositive)
        {
            card.Value = Rules.Count(count);
            card.Status = StatusKind.Run;
            card.ValueStatus = alarmWhenPositive && count > 0 ? StatusKind.Alarm : (StatusKind?)null;
        }

        protected static StatusKind KindOf(string reason) { return reason == null ? StatusKind.Run : StatusKind.Alarm; }
    }
}
