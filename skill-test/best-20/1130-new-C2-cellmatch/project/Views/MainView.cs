using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>셀 매칭 적층 화면. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly List<StackedCell> _stack = new List<StackedCell>();
        private StackedCell _last;   // 직전에 스캔한 셀(거부 셀을 빼면 null)
        private string _serial;
        private string _duplicateNote;   // 중복 스캔 안내(자리를 쓰지 않음). 다음 스캔·셀 제거 때 지운다

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _next = new ApcValueCard { Title = "다음 적층 자리", Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _remove = Button("거부 셀 뺌", ApcButtonVariant.Normal, 130);
        private readonly ApcButton _confirm = Button("모듈 적층 확정", ApcButtonVariant.Primary, 170);
        private readonly Label _reason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly SeatBoard _seats = new SeatBoard { Dock = DockStyle.Fill };
        private readonly DeviationBoard _bars = new DeviationBoard { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("셀 매칭 적층")
        {
            _source = source;
            _serial = source.GetModuleSerial();
            foreach (ScanRecord r in source.GetStackScans())
            {
                CellMeasurement m = source.GetMeasurement(r.CellId);
                if (m == null) continue;
                _last = CellJudge.Judge(m, r.Time, _stack);
                _stack.Add(_last);
            }

            _scan.Width = S(300);
            _strip.SetItems("모듈 시리얼", "기준 셀 전압 (V)", "적층 (장)");
            _strip.Dock = DockStyle.None;
            _next.Unit = "/ " + CellJudge.SlotCount;
            BuildGrid();
            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Alarm, "거부"),
                new ApcLampValue(StatusKind.Warn, "다음 자리"), new ApcLampValue(StatusKind.Stop, "빈 자리"));

            // Fill 먼저, Top 줄은 화면 아래쪽 것부터
            Body.Controls.Add(FillColumns(new Control[]
            {
                Titled("적층 도식", _seats),
                Titled("전압 편차 (mV) · 매칭 ±" + CellJudge.VoltageDevLimitMv.ToString("0.0"), _bars),
                Titled("적층 셀", _grid, legend)
            }, new[] { 17f, 22f, 61f }));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Row(Caption("셀 스캔"), _scan, _remove, _confirm, _reason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _next }, new[] { 75f, 25f }));

            ShowState();
            _scan.Scanned += (s, e) => e.Accepted = OnScan(e.Code);
            _remove.Click += (s, e) => RemoveRejected();
            _confirm.Click += (s, e) => ConfirmModule();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private bool RejectPending { get { return _stack.Count > 0 && !_stack[_stack.Count - 1].Ok; } }
        private int OkCount { get { int n = 0; foreach (StackedCell c in _stack) if (c.Ok) n++; return n; } }
        private bool Complete { get { return _stack.Count == CellJudge.SlotCount && !RejectPending; } }

        private bool OnScan(string code)
        {
            code = (code ?? "").Trim();
            if (!CellJudge.IsCellId(code)) { WarnAfterScan("셀 ID 형식이 아닙니다 · " + code); return false; }
            if (RejectPending) { WarnAfterScan("거부 셀을 먼저 빼야 다음 셀을 스캔할 수 있습니다."); return false; }
            if (_stack.Count >= CellJudge.SlotCount) { WarnAfterScan("12장이 모두 쌓였습니다. 모듈 적층을 확정하세요."); return false; }
            int dup = _stack.FindIndex(c => c.CellId == code);
            if (dup >= 0)
            {
                _duplicateNote = "중복 스캔 (" + (dup + 1) + "번 자리에 있음)";
                ShowState();
                return false;
            }
            CellMeasurement m = _source.GetMeasurement(code);
            if (m == null) { WarnAfterScan("검사 이력이 없는 셀입니다 · " + code); return false; }

            _duplicateNote = null;
            _last = CellJudge.Judge(m, DateTime.Now, _stack);
            _stack.Add(_last);
            ShowState();
            return _last.Ok;   // 거부는 붉은 피드백, 사유는 판정판에
        }

        private void RemoveRejected()
        {
            if (!RejectPending) return;
            int seat = _stack.Count;
            if (!ApcDialog.Confirm(FindForm(), seat + "번 자리의 거부 셀을 지그에서 뺐습니까?", "뺐음", ApcButtonVariant.Primary)) return;
            _stack.RemoveAt(_stack.Count - 1);
            _last = null;
            _duplicateNote = null;
            ShowState();
        }

        private void ConfirmModule()
        {
            if (!Complete) return;
            decimal maxDev = 0m;
            foreach (StackedCell c in _stack) if (c.VoltageDevMv.HasValue) maxDev = Math.Max(maxDev, Math.Abs(c.VoltageDevMv.Value));
            using (var dlg = new StackConfirmDialog(_serial, OkCount, 0, maxDev))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ConfirmModule(_serial, dlg.EmployeeId, dlg.OkCellCount, dlg.MaxDeviationMv);
            }
            ApcDialog.Alert(FindForm(), "모듈 " + _serial + " 적층을 확정했습니다.");
            _stack.Clear();
            _last = null;
            _duplicateNote = null;
            _serial = _source.GetModuleSerial();
            ShowState();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void BuildGrid()
        {
            _grid.Columns.Add("seat", "자리");
            _grid.Columns.Add("id", "셀 ID");
            _grid.Columns.Add("v", "전압(V)");
            _grid.Columns.Add("r", "내부저항(mΩ)");
            _grid.Columns.Add("dv", "전압 편차(mV)");
            _grid.Columns.Add("dr", "저항 편차(mΩ)");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add(new ApcLampColumn { Name = "verdict", HeaderText = "판정" });
            _grid.Columns.Add("reason", "사유");
            int[] widths = { 56, 170, 84, 124, 128, 132, 84 };
            for (int i = 0; i < widths.Length; i++) _grid.Columns[i].Width = S(widths[i]);
            _grid.Columns["reason"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["reason"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (DataGridViewColumn c in _grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        // 화면의 모든 표시는 _stack 한 곳에서 다시 만든다.
        private void ShowState()
        {
            bool pending = RejectPending, full = Complete;
            int seatCount = _stack.Count;

            _grid.Rows.Clear();
            for (int seat = 1; seat <= CellJudge.SlotCount; seat++)
            {
                StackedCell c = seat <= seatCount ? _stack[seat - 1] : null;
                StatusKind kind = c == null ? (seat == seatCount + 1 && !pending ? StatusKind.Warn : StatusKind.Stop)
                                            : (c.Ok ? StatusKind.Run : StatusKind.Alarm);
                string word = c == null ? (kind == StatusKind.Warn ? "다음 자리" : "빈 자리") : (c.Ok ? "OK" : "거부");
                _seats.SetSeat(seat, kind, word);
                _bars.SetBar(seat, c == null ? null : c.VoltageDevMv, kind);
                AddRow(seat, c, kind, word);
            }

            ShowJudge(pending, full);
            ShowNext(pending, full);
            ShowInfo(seatCount);

            _remove.Enabled = pending;
            _confirm.Enabled = full;
            _reason.Text = pending ? "거부 셀 남음 · 확정 불가" : !full ? "적층 " + OkCount + "/" + CellJudge.SlotCount + " · 확정 불가" : "";
            _reason.ForeColor = pending ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void AddRow(int seat, StackedCell c, StatusKind kind, string word)
        {
            if (c == null) { _grid.Rows.Add(seat, "", "", "", "", "", "", new ApcLampValue(kind, word), ""); return; }
            int row = _grid.Rows.Add(seat, c.CellId, c.VoltageV.ToString("0.000"), c.ResistanceMohm.ToString("0.00"),
                c.VoltageDevMv.HasValue ? CellJudge.Signed(c.VoltageDevMv.Value, "0.0") : "",
                c.ResistanceDevMohm.HasValue ? CellJudge.Signed(c.ResistanceDevMohm.Value, "0.00") : "",
                c.Time.ToString("HH:mm:ss"), new ApcLampValue(kind, word), c.ShortReason);
            string bad = c.Reject == RejectKind.VoltageRange ? "v" : c.Reject == RejectKind.ResistanceRange ? "r"
                       : c.Reject == RejectKind.VoltageDeviation ? "dv" : c.Reject == RejectKind.ResistanceDeviation ? "dr"
                       : null;
            if (bad == null) return;
            DataGridViewCellStyle style = _grid.Rows[row].Cells[bad].Style;
            style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void ShowJudge(bool pending, bool full)
        {
            if (_duplicateNote != null)
            {
                _judge.Text = "거부";
                _judge.Status = StatusKind.Alarm;
                _judge.SubText = _duplicateNote;
                return;
            }
            if (_last == null)
            {
                _judge.Text = "READY";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = (_stack.Count + 1) + "번 자리 · 셀을 스캔하세요";
                return;
            }
            _judge.Text = _last.Ok ? "OK" : "거부";
            _judge.Status = _last.Ok ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = _stack.Count + "번 · " + (_last.Ok ? _last.CellId : _last.Reason);
        }

        private void ShowNext(bool pending, bool full)
        {
            if (full) { _next.Value = "완료"; _next.Unit = ""; _next.Status = StatusKind.Run; _next.Footer = "모듈 적층 확정"; return; }
            _next.Value = (pending ? _stack.Count : _stack.Count + 1).ToString();
            _next.Unit = "/ " + CellJudge.SlotCount;
            _next.Status = StatusKind.Warn;
            _next.Footer = pending ? "거부 셀을 먼저 빼세요" : "셀 스캔 대기";
        }

        private void ShowInfo(int seatCount)
        {
            StackedCell reference = seatCount > 0 && _stack[0].Ok ? _stack[0] : null;
            _strip.SetValue("모듈 시리얼", _serial);
            _strip.SetValue("기준 셀 전압 (V)", reference == null ? "" : reference.VoltageV.ToString("0.000"));
            _strip.SetValue("적층 (장)", OkCount + " / " + CellJudge.SlotCount);
            _strip.Width = _strip.PreferredWidth;
        }
    }
}
