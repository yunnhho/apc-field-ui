using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using DiscFinalCheck.Data;

namespace DiscFinalCheck.Views
{
    /// <summary>
    /// 디스크 최종 치수 검사 판정 화면: 판정판(맨 위) → 스캔 + [NG 처리 등록] → 측정 카드 4 → 오늘 집계 카드 4 → 오늘 이력.
    /// NG가 나면 처리 등록 전까지 스캔을 막고 이유를 글로 보인다. 폐기 등록된 시리얼은 검사하지 않는다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _register;
        private readonly Label _reason = Caption("");
        private readonly ApcValueCard _outer = Card("외경", "기준 280.00 ± 0.10");
        private readonly ApcValueCard _thickness = Card("두께", "기준 22.00 ± 0.05");
        private readonly ApcValueCard _runout = Card("런아웃", "기준 0.030 이하");
        private readonly ApcValueCard _parallelism = Card("평행도", "기준 0.010 이하");
        private readonly ApcValueCard _total = Card("검사 수", "", "EA");
        private readonly ApcValueCard _ok = Card("OK", "", "EA");
        private readonly ApcValueCard _ng = Card("NG", "", "EA");
        private readonly ApcValueCard _rate = Card("불량률", "경고 2.0 초과", "%");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private DiscMeasurement _pending;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("디스크 최종 치수 검사")
        {
            _source = source;
            _scan.Width = S(300);
            _register = Button("NG 처리 등록", ApcButtonVariant.Primary, 150);
            _rate.ShowLamp = true;

            BuildGrid();
            var history = source.GetTodayHistory();
            for (int i = history.Count - 1; i >= 0; i--) InsertRecord(history[i]);

            // Top 도킹은 나중에 Add한 것이 위 → 이력(Fill) 먼저, 맨 위 판정판은 마지막
            Body.Controls.Add(Titled("오늘 검사 이력", _grid));
            Body.Controls.Add(Columns(S(120), new Control[] { _total, _ok, _ng, _rate }));
            Body.Controls.Add(Columns(S(130), new Control[] { _outer, _thickness, _runout, _parallelism }));
            Body.Controls.Add(Row(Caption("디스크 시리얼"), _scan, _register, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            _pending = source.GetPendingNg();
            if (history.Count > 0 && _pending != null) ShowResult(_pending);
            else ShowWaiting();
            ShowCounts();
            ShowBlockState();

            // 이벤트는 컨트롤을 다 만든 뒤 마지막에 연결한다
            _scan.Scanned += OnScanned;
            _register.Click += (s, e) => RegisterNg();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
            ShowBlockState();   // 핸들이 생긴 뒤 막힘 모양(비활성 색)을 다시 적용
        }

        // ---- 흐름: 스캔 → 측정·판정 → (NG면) 처리 등록 → 다음 스캔 ----

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            if (_pending != null) { e.Accepted = false; WarnAfterScan("NG 처리 등록 후 스캔하세요 · " + _pending.Serial); return; }
            if (!DiscSpec.IsSerial(code)) { e.Accepted = false; WarnAfterScan("디스크 시리얼이 아닙니다 · " + code); return; }
            if (_source.IsScrapped(code))
            {
                e.Accepted = false;
                ShowScrapped(code);
                WarnAfterScan("이미 폐기 등록된 디스크입니다. 검사할 수 없습니다 · " + code);
                return;
            }
            var m = _source.Measure(code);
            InsertRecord(m);
            if (DiscSpec.Faults(m).Count > 0) _pending = m;
            ShowResult(m);
            ShowCounts();
            ShowBlockState();
            e.Accepted = true;   // 판정 결과와 무관하게 스캔 자체는 정상 수신
        }

        private void RegisterNg()
        {
            if (_pending == null) return;
            using (var dlg = new NgDispositionDialog(_pending))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.RegisterDisposition(_pending.Serial, dlg.Disposition, dlg.ChiefBadge);
            }
            _pending = null;
            ShowWaiting();
            ShowBlockState();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        // ---- 화면 갱신 ----

        private void ShowResult(DiscMeasurement m)
        {
            var faults = DiscSpec.Faults(m);
            bool ok = faults.Count == 0;
            _judge.Text = ok ? "OK" : "NG";
            _judge.Status = ok ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = ok ? m.Serial : m.Serial + " · " + faults[0].Reason + (faults.Count > 1 ? " 외 " + (faults.Count - 1) + "항목" : "");
            ShowValue(_outer, m.Outer, "0.00", DiscSpec.OuterFault(m.Outer));
            ShowValue(_thickness, m.Thickness, "0.00", DiscSpec.ThicknessFault(m.Thickness));
            ShowValue(_runout, m.Runout, "0.000", DiscSpec.RunoutFault(m.Runout));
            ShowValue(_parallelism, m.Parallelism, "0.000", DiscSpec.ParallelismFault(m.Parallelism));
        }

        private void ShowWaiting()
        {
            _judge.Text = "READY";
            _judge.Status = StatusKind.Stop;
            _judge.SubText = "시리얼을 스캔하세요";
            ClearValues();
        }

        private void ShowScrapped(string serial)
        {
            _judge.Text = "검사 불가";
            _judge.Status = StatusKind.Warn;
            _judge.SubText = serial + " · 폐기 등록된 디스크";
            ClearValues();
        }

        private void ClearValues()
        {
            foreach (var c in new[] { _outer, _thickness, _runout, _parallelism }) { c.Value = ""; c.Status = StatusKind.Stop; }
        }

        private static void ShowValue(ApcValueCard card, decimal value, string format, Fault fault)
        {
            card.Value = value.ToString(format, CultureInfo.InvariantCulture);
            card.Status = fault == null ? StatusKind.Run : StatusKind.Alarm;
        }

        // 스캔 칸과 [NG 처리 등록]은 서로 반대로 열린다. 막힌 쪽의 이유를 한 줄로 보인다.
        private void ShowBlockState()
        {
            bool blocked = _pending != null;
            _scan.Enabled = !blocked;
            _register.Enabled = blocked;
            _reason.Text = blocked ? "NG 처리 등록 후 다음 디스크를 스캔할 수 있습니다" : "";
            if (!blocked && IsHandleCreated) _scan.Focus();
        }

        private void ShowCounts()
        {
            int total = _source.GetTodayInspected(), ng = _source.GetTodayNg();
            _total.Value = total.ToString("#,0", CultureInfo.InvariantCulture);
            _ok.Value = (total - ng).ToString("#,0", CultureInfo.InvariantCulture);
            _ng.Value = ng.ToString("#,0", CultureInfo.InvariantCulture);
            _ng.Status = StatusKind.Run;   // 하루 집계라 테두리 없이 — 글자색만
            _ng.ValueStatus = ng > 0 ? StatusKind.Alarm : (StatusKind?)null;
            var rate = DiscSpec.Rate(total, ng);
            _rate.Value = rate.HasValue ? rate.Value.ToString("0.0", CultureInfo.InvariantCulture) : "";
            _rate.Status = rate.HasValue ? (DiscSpec.RateWarns(rate) ? StatusKind.Warn : StatusKind.Run) : StatusKind.Stop;
        }

        // ---- 이력 표 ----

        private const int ItemWidth = 130;

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("serial", "시리얼");
            _grid.Columns.Add("outer", "외경(mm)");
            _grid.Columns.Add("thickness", "두께(mm)");
            _grid.Columns.Add("runout", "런아웃(mm)");
            _grid.Columns.Add("parallelism", "평행도(mm)");
            _grid.Columns.Add("result", "판정");
            for (int i = 1; i < _grid.Columns.Count - 1; i++) _grid.Columns[i].Width = S(i == 2 ? 190 : (i == 1 ? 120 : ItemWidth));
            var result = _grid.Columns["result"];
            result.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글자 열 하나만 Fill
            result.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void InsertRecord(DiscMeasurement m)
        {
            var inv = CultureInfo.InvariantCulture;
            var faults = DiscSpec.Faults(m);
            string verdict = "OK";
            if (faults.Count > 0)
            {
                var names = new List<string>();
                foreach (var f in faults) names.Add(f.Item);
                verdict = "NG · " + string.Join("·", names.ToArray());
            }
            _grid.Rows.Insert(0, faults.Count == 0 ? StatusKind.Run : StatusKind.Alarm, m.Time.ToString("HH:mm:ss", inv), m.Serial,
                m.Outer.ToString("0.00", inv), m.Thickness.ToString("0.00", inv), m.Runout.ToString("0.000", inv),
                m.Parallelism.ToString("0.000", inv), verdict);
            var cells = _grid.Rows[0].Cells;
            Mark(cells["outer"], DiscSpec.OuterFault(m.Outer));
            Mark(cells["thickness"], DiscSpec.ThicknessFault(m.Thickness));
            Mark(cells["runout"], DiscSpec.RunoutFault(m.Runout));
            Mark(cells["parallelism"], DiscSpec.ParallelismFault(m.Parallelism));
        }

        private static void Mark(DataGridViewCell cell, Fault fault)
        {
            if (fault == null) return;
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private static ApcValueCard Card(string title, string footer, string unit = "mm")
        {
            return new ApcValueCard { Title = title, Unit = unit, Footer = footer, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
