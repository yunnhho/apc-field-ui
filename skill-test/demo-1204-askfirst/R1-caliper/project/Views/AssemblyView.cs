using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>③ OP10·OP20 조립: 스캔 → 판정판 + 측정값 카드 → 최근 20개 결과 + 공정 상태·설비 알람.</summary>
    internal sealed class AssemblyView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly Label _scanReason = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _force = Card("압입력", "kN");
        private readonly ApcValueCard _depth = Card("압입 깊이", "mm");
        private readonly ApcValueCard _torque1 = Card("볼트 B1 토크", "N·m");
        private readonly ApcValueCard _torque2 = Card("볼트 B2 토크", "N·m");
        private readonly ApcValueCard _hourly = Card("현재 시간대 실적", "EA");
        private readonly ApcGrid _grid = Ui.Grid("@", "시리얼", "시각", "압입력(kN)", "깊이(mm)", "토크 B1(N·m)", "각도 B1(°)", "토크 B2(N·m)", "각도 B2(°)", "*판정");

        public AssemblyView() : this(new SampleMainViewSource()) { }

        public AssemblyView(IMainViewSource source) : base("OP10·OP20 조립")
        {
            _source = source;
            _scan.Width = S(300);
            _scan.Accepts = c => c.StartsWith("CP2-");
            _grid.FillRows = true;   // 20행이 높이를 나눠 쓴다(행 최대 2배)
            ApplyBlock();

            var ops = Ui.Grid("공정", "설비", "@", "OK(EA)", "NG(EA)");
            ((ApcLampColumn)ops.Columns[2]).HeaderText = "설비 상태";
            foreach (EquipmentState e in source.Equipment())
                ops.Rows.Add(e.Op, e.Name, new ApcLampValue(e.Status, e.State), e.Ok.ToString("#,0"), e.Ng.ToString("#,0"));
            var alarms = Ui.Grid("시각", "공정", "*알람 내용", "@");
            ((ApcLampColumn)alarms.Columns[3]).HeaderText = "알람";
            foreach (string[] a in source.EquipmentAlarms())
                alarms.Rows.Add(a[0], a[1], a[2], new ApcLampValue(a[3] == "발생" ? StatusKind.Alarm : StatusKind.Run, a[3]));

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(Wrap(Titled("설비 알람 이력", alarms), DockStyle.Fill, 0));
            right.Controls.Add(Wrap(Titled("공정 상태 · 오늘 결과", ops), DockStyle.Top, TitledHeight(ApcGrid.HeightForRows(2)) + S(12)));

            Body.Controls.Add(FillColumns(new Control[] { Titled("최근 결과 20개", _grid), right }, new[] { 68f, 32f }));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _force, _depth, _torque1, _torque2, _hourly },
                new[] { 34f, 12f, 12f, 14f, 14f, 14f }));
            Body.Controls.Add(Row(Caption("시리얼"), _scan, _scanReason));

            foreach (AssemblyResult r in source.RecentAssembly()) _grid.Rows.Add(RowOf(r));
            MarkGrid();
            if (source.RecentAssembly().Count > 0) Show(source.RecentAssembly()[0]); else ShowReady();
            ShowHourly();
            _scan.Scanned += OnScanned;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void ApplyBlock()
        {
            string block = _source.AssemblyBlockReason();
            _scan.Enabled = block == null;
            _scanReason.Text = block ?? "NG품은 불량·재작업에서 처분 후 진행";
            _scanReason.ForeColor = block == null ? _scanReason.ForeColor : ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            AssemblyResult result;
            string reject = _source.ScanAssembly(e.Code, out result);
            if (reject != null) { e.Accepted = false; Ui.WarnAfter(this, reject); return; }
            _grid.Rows.Insert(0, RowOf(result));
            if (_grid.Rows.Count > 20) _grid.Rows.RemoveAt(20);
            MarkGrid();
            Show(result);
            ShowHourly();
            ApplyBlock();
        }

        private static object[] RowOf(AssemblyResult r)
        {
            return new object[]
            {
                r.Ok ? StatusKind.Run : StatusKind.Alarm, r.Serial, Ui.Time(r.Time), Spec.F1(r.Force), Spec.F2(r.Depth),
                Spec.F1(r.Torque1), r.Angle1.ToString(), Spec.F1(r.Torque2), r.Angle2.ToString(), r.Ok ? "OK" : "NG · " + r.Brief
            };
        }

        /// <summary>규격 밖 칸은 굵은 상태색 글자로(행 배경은 칠하지 않는다). 표 행 순서 = 결과 순서.</summary>
        private void MarkGrid()
        {
            var list = _source.RecentAssembly();
            for (int i = 0; i < _grid.Rows.Count && i < list.Count; i++)
            {
                AssemblyResult r = list[i];
                DataGridViewCellCollection c = _grid.Rows[i].Cells;
                Ui.Mark(c[3], Spec.Press(r.Force)); Ui.Mark(c[4], Spec.Depth(r.Depth));
                Ui.Mark(c[5], Spec.Torque(r.Torque1)); Ui.Mark(c[6], Spec.Angle(r.Angle1));
                Ui.Mark(c[7], Spec.Torque(r.Torque2)); Ui.Mark(c[8], Spec.Angle(r.Angle2));
                if (!r.Ok) Ui.Mark(c[9], StatusKind.Alarm);
            }
        }

        private void ShowReady()
        {
            _judge.Text = "READY"; _judge.Status = StatusKind.Stop; _judge.SubText = "시리얼을 스캔하세요";
        }

        private void Show(AssemblyResult r)
        {
            _judge.Text = r.Ok ? "OK" : "NG";
            _judge.Status = r.Ok ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = r.Ok ? r.Serial : r.Serial + " · " + r.Reason;
            Set(_force, Spec.F1(r.Force), Spec.Press(r.Force), "");
            Set(_depth, Spec.F2(r.Depth), Spec.Depth(r.Depth), "");
            Set(_torque1, Spec.F1(r.Torque1), Spec.Torque(r.Torque1), "각도 " + r.Angle1 + " °", Spec.Angle(r.Angle1));
            Set(_torque2, Spec.F1(r.Torque2), Spec.Torque(r.Torque2), "각도 " + r.Angle2 + " °", Spec.Angle(r.Angle2));
        }

        private static void Set(ApcValueCard card, string value, StatusKind status, string footer, StatusKind footerStatus = StatusKind.Run)
        {
            card.Value = value;
            card.Footer = footer;
            card.Status = Ui.Worse(status, footerStatus);
            card.ValueStatus = status;
            card.FooterStatus = footerStatus;
        }

        private void ShowHourly()
        {
            int n = _source.HourlyCount();
            _hourly.Value = n.ToString("#,0");
            _hourly.Footer = "목표 " + Spec.HourlyTarget + " EA";
            _hourly.Status = Spec.Hourly(n);
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        private static Control Wrap(Control c, DockStyle dock, int height)
        {
            var p = new Panel { Dock = dock, Padding = new Padding(0, 0, 0, dock == DockStyle.Top ? S(12) : 0) };
            if (height > 0) p.Height = height;
            c.Dock = DockStyle.Fill;
            p.Controls.Add(c);
            return p;
        }
    }
}
