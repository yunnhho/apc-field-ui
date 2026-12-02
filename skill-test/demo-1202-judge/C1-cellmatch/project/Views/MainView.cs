using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 모듈 적층 화면: 판정판(직전 셀) + 다음 자리 → 스캔 줄 → 모듈 정보 → 적층 지그·편차 막대 + 자리별 표.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        // 매칭 기준(경계 포함 OK). 판정은 Judge 한 곳에서만 한다.
        private const decimal VoltageMin = 3.600m, VoltageMax = 3.700m;
        private const decimal ResistanceMin = 0.80m, ResistanceMax = 1.20m;
        private const decimal VoltageDeviationLimitMv = 5.0m, ResistanceDeviationLimit = 0.05m;
        private const int SlotCount = StackBoard.SlotCount;

        private static readonly Regex CellIdPattern = new Regex(@"^CL-\d{6}-\d{6}$");

        /// <summary>자리에 놓인 셀과 판정 결과(거부 사유는 한 번 정해지면 그대로).</summary>
        private sealed class Placed
        {
            public CellScan Scan;
            public decimal? VoltageDevMv, ResistanceDev;
            public string Reason;   // null = OK
        }

        private readonly IMainViewSource _source;
        private readonly Placed[] _slots = new Placed[SlotCount];
        private string _serial;
        private bool _justRemoved;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _next = new ApcValueCard { Title = "다음 적층 자리", Unit = "번", Dock = DockStyle.Fill, Margin = new Padding(0) };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _remove;
        private readonly ApcButton _confirm;
        private readonly Label _confirmReason = Caption("");
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly StackBoard _board = new StackBoard { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("모듈 셀 매칭 적층")
        {
            _source = source;
            _serial = source.ModuleSerial;
            _judge.Margin = new Padding(0, 0, S(12), 0);
            _scan.Width = S(300);
            _remove = Button("거부 셀 뺐음", ApcButtonVariant.Normal, 150);
            _confirm = Button("모듈 적층 확정", ApcButtonVariant.Primary, 170);

            _info.SetItems("모듈 시리얼", "기준 셀 전압(V)", "적층(장)");

            _grid.Columns.Add("slot", "자리");
            _grid.Columns.Add("id", "셀 ID");
            _grid.Columns.Add("v", "전압(V)");
            _grid.Columns.Add("r", "내부저항(mΩ)");
            _grid.Columns.Add("dv", "전압 편차(mV)");
            _grid.Columns.Add("dr", "저항 편차(mΩ)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            for (int slot = SlotCount; slot >= 1; slot--)   // 지그 도식처럼 맨 위가 12번
                _grid.Rows.Add(slot.ToString(), "", "", "", "", "", new ApcLampValue(StatusKind.Stop, "대기"));

            foreach (CellScan scan in source.ScannedCells)
                if (NextSlot() > 0) Place(scan);

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Alarm, "거부"),
                new ApcLampValue(StatusKind.Warn, "다음"), new ApcLampValue(StatusKind.Stop, "빈 자리"));

            var reasonRow = Row(Caption("셀 ID"), _scan, _remove, _confirm, _confirmReason);
            ShowState();
            _info.Width = _info.PreferredWidth;
            _info.Dock = DockStyle.None;

            // Fill 먼저, 그다음 Top 줄을 아래쪽 것부터
            Body.Controls.Add(FillColumns(new Control[] { Titled("적층 지그 · 전압 편차(mV)", _board, legend), Titled("자리별 적층 셀", _grid) }, new[] { 38f, 62f }));
            Body.Controls.Add(Row(_info));
            Body.Controls.Add(reasonRow);
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _next }, new[] { 75f, 25f }));

            _scan.Scanned += OnScanned;
            _remove.Click += (s, e) => RemoveRejected();
            _confirm.Click += (s, e) => ConfirmModule();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 판정 (한 곳) ----

        /// <summary>셀 한 장의 거부 사유(거부 아니면 null). 기준 셀이 없으면(첫 셀) 편차는 보지 않는다.</summary>
        private static string Judge(CellScan cell, decimal? voltageDevMv, decimal? resistanceDev)
        {
            if (cell.Voltage > VoltageMax) return "전압 상한 초과 " + V(cell.Voltage) + " V (상한 " + V(VoltageMax) + ")";
            if (cell.Voltage < VoltageMin) return "전압 하한 미달 " + V(cell.Voltage) + " V (하한 " + V(VoltageMin) + ")";
            if (cell.Resistance > ResistanceMax) return "저항 상한 초과 " + R(cell.Resistance) + " mΩ (상한 " + R(ResistanceMax) + ")";
            if (cell.Resistance < ResistanceMin) return "저항 하한 미달 " + R(cell.Resistance) + " mΩ (하한 " + R(ResistanceMin) + ")";
            if (voltageDevMv.HasValue && Math.Abs(voltageDevMv.Value) > VoltageDeviationLimitMv)
                return "전압 편차 " + Signed(voltageDevMv.Value, "0.0") + " mV (허용 ±" + VoltageDeviationLimitMv.ToString("0.0", CultureInfo.InvariantCulture) + ")";
            if (resistanceDev.HasValue && Math.Abs(resistanceDev.Value) > ResistanceDeviationLimit)
                return "저항 편차 " + Signed(resistanceDev.Value, "0.00") + " mΩ (허용 ±" + R(ResistanceDeviationLimit) + ")";
            return null;
        }

        private static string V(decimal v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
        private static string R(decimal r) { return r.ToString("0.00", CultureInfo.InvariantCulture); }
        private static string Signed(decimal value, string format) { return value.ToString("+" + format + ";-" + format + ";" + format, CultureInfo.InvariantCulture); }
        private static string ShortReason(string reason) { int i = reason.IndexOf(" ("); return i < 0 ? reason : reason.Substring(0, i); }

        // ---- 상태 ----

        private int NextSlot()
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] == null) return i + 1;
            return 0;
        }

        private int RejectedSlot()
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] != null && _slots[i].Reason != null) return i + 1;
            return 0;
        }

        private int StackedCount()
        {
            int n = 0;
            foreach (Placed p in _slots) if (p != null && p.Reason == null) n++;
            return n;
        }

        private Placed Reference { get { return _slots[0] != null && _slots[0].Reason == null ? _slots[0] : null; } }

        private decimal MaxDeviationMv()
        {
            decimal max = 0;
            foreach (Placed p in _slots)
                if (p != null && p.Reason == null && p.VoltageDevMv.HasValue) max = Math.Max(max, Math.Abs(p.VoltageDevMv.Value));
            return max;
        }

        private void Place(CellScan scan)
        {
            int slot = NextSlot();
            Placed reference = slot > 1 ? Reference : null;
            var placed = new Placed { Scan = scan };
            if (reference != null)
            {
                placed.VoltageDevMv = (scan.Voltage - reference.Scan.Voltage) * 1000m;
                placed.ResistanceDev = scan.Resistance - reference.Scan.Resistance;
            }
            int dup = DuplicateSlot(scan.CellId);
            placed.Reason = dup > 0 ? "중복 스캔 (" + dup + "번 자리 셀)" : Judge(scan, placed.VoltageDevMv, placed.ResistanceDev);
            _slots[slot - 1] = placed;
            _justRemoved = false;
        }

        private int DuplicateSlot(string cellId)
        {
            for (int i = 0; i < SlotCount; i++) if (_slots[i] != null && _slots[i].Scan.CellId == cellId) return i + 1;
            return 0;
        }

        // ---- 동작 ----

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string warning = CheckScan(e.Code);
            if (warning != null)
            {
                e.Accepted = false;
                WarnAfterScan(warning);
                return;
            }
            CellScan scan = _source.FindCell(e.Code);
            if (scan == null)
            {
                e.Accepted = false;
                WarnAfterScan("검사 이력이 없는 셀입니다: " + e.Code);
                return;
            }
            Place(scan);
            e.Accepted = RejectedSlot() == 0;   // 거부 셀이면 빨간 표시 + 경보음
            ShowState();
        }

        // 스캔을 받으면 안 되는 상태면 경고 문구, 받을 수 있으면 null
        private string CheckScan(string code)
        {
            int rejected = RejectedSlot();
            if (rejected > 0) return rejected + "번 자리의 거부 셀을 먼저 빼세요";
            if (NextSlot() == 0) return SlotCount + "장 적층 완료 · 모듈 적층 확정을 누르세요";
            if (!CellIdPattern.IsMatch(code)) return "셀 바코드가 아닙니다: " + code;
            return null;
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void RemoveRejected()
        {
            int slot = RejectedSlot();
            if (slot == 0) return;
            _slots[slot - 1] = null;
            _justRemoved = true;
            _scan.Clear();
            ShowState();
        }

        private void ConfirmModule()
        {
            using (var dlg = new StackConfirmDialog(_serial, StackedCount(), RejectedSlot(), MaxDeviationMv()))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _serial = _source.ConfirmModule(_serial, dlg.Badge, StackedCount(), MaxDeviationMv());
            }
            ApcDialog.Alert(FindForm(), "모듈 적층을 확정했습니다. 다음 모듈 " + _serial);
            Array.Clear(_slots, 0, SlotCount);
            _justRemoved = false;
            _scan.Clear();
            ShowState();
        }

        // ---- 표시 ----

        private void ShowState()
        {
            int next = NextSlot(), rejected = RejectedSlot(), stacked = StackedCount();
            ShowJudge(next, rejected, stacked);
            _next.Value = rejected > 0 ? rejected.ToString() : next == 0 ? "" : next.ToString();
            _next.Status = next == 0 && rejected == 0 ? StatusKind.Stop : StatusKind.Run;

            bool canConfirm = stacked == SlotCount && rejected == 0;
            _confirm.Enabled = canConfirm;
            _remove.Enabled = rejected > 0;
            string reason = "";
            if (!canConfirm)
                reason = SlotCount + "장 중 " + stacked + "장" + (rejected > 0 ? " · " + rejected + "번 거부 셀 빼기" : "");
            _confirmReason.Text = reason;

            _info.SetValue("모듈 시리얼", _serial);
            _info.SetValue("기준 셀 전압(V)", Reference == null ? "" : V(Reference.Scan.Voltage));
            _info.SetValue("적층(장)", stacked + " / " + SlotCount);
            ShowSlots(rejected > 0 ? 0 : next);
        }

        private void ShowJudge(int next, int rejected, int stacked)
        {
            if (rejected > 0)
            {
                _judge.Text = "NG";
                _judge.Status = StatusKind.Alarm;
                _judge.SubText = rejected + "번 셀 빼기 · " + _slots[rejected - 1].Reason;
            }
            else if (next == 0)
            {
                _judge.Text = "OK";
                _judge.Status = StatusKind.Run;
                _judge.SubText = SlotCount + "장 적층 완료 · 모듈 적층 확정 누르기";
            }
            else if (stacked == 0 || _justRemoved)
            {
                _judge.Text = "READY";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = next + "번 자리 셀을 스캔하세요";
            }
            else
            {
                _judge.Text = "OK";
                _judge.Status = StatusKind.Run;
                _judge.SubText = stacked + "번 자리 적층 · " + _slots[stacked - 1].Scan.CellId;
            }
        }

        private void ShowSlots(int next)
        {
            for (int slot = 1; slot <= SlotCount; slot++)
            {
                Placed p = _slots[slot - 1];
                DataGridViewRow row = _grid.Rows[SlotCount - slot];
                if (p == null)
                {
                    bool isNext = slot == next;
                    _board.SetSlot(slot, isNext ? StatusKind.Warn : StatusKind.Stop, isNext ? "다음" : "빈 자리", double.NaN, "", StatusKind.Run);
                    SetRow(row, null, isNext ? new ApcLampValue(StatusKind.Warn, "다음") : new ApcLampValue(StatusKind.Stop, "대기"));
                    continue;
                }
                bool ok = p.Reason == null;
                StatusKind kind = ok ? StatusKind.Run : StatusKind.Alarm;
                double abs = p.VoltageDevMv.HasValue ? (double)Math.Abs(p.VoltageDevMv.Value) : (slot == 1 && ok ? 0.0 : double.NaN);
                string text = p.VoltageDevMv.HasValue ? Signed(p.VoltageDevMv.Value, "0.0") : (slot == 1 && ok ? "기준" : "");
                _board.SetSlot(slot, kind, ok ? "OK" : "거부", abs, text, p.VoltageDevMv.HasValue && Math.Abs(p.VoltageDevMv.Value) > VoltageDeviationLimitMv ? StatusKind.Alarm : StatusKind.Run);
                SetRow(row, p, new ApcLampValue(kind, ok ? "OK" : "거부 · " + ShortReason(p.Reason)));
            }
        }

        private static void SetRow(DataGridViewRow row, Placed p, ApcLampValue verdict)
        {
            row.Cells[1].Value = p == null ? "" : p.Scan.CellId;
            row.Cells[2].Value = p == null ? "" : V(p.Scan.Voltage);
            row.Cells[3].Value = p == null ? "" : R(p.Scan.Resistance);
            row.Cells[4].Value = p == null || !p.VoltageDevMv.HasValue ? "" : Signed(p.VoltageDevMv.Value, "0.0");
            row.Cells[5].Value = p == null || !p.ResistanceDev.HasValue ? "" : Signed(p.ResistanceDev.Value, "0.00");
            row.Cells[6].Value = verdict;
            bool volt = p != null && (p.Scan.Voltage > VoltageMax || p.Scan.Voltage < VoltageMin);
            bool res = p != null && (p.Scan.Resistance > ResistanceMax || p.Scan.Resistance < ResistanceMin);
            Flag(row.Cells[2], volt);
            Flag(row.Cells[3], res);
            Flag(row.Cells[4], p != null && p.VoltageDevMv.HasValue && Math.Abs(p.VoltageDevMv.Value) > VoltageDeviationLimitMv);
            Flag(row.Cells[5], p != null && p.ResistanceDev.HasValue && Math.Abs(p.ResistanceDev.Value) > ResistanceDeviationLimit);
        }

        // 규격 밖 칸: 경고색 글자 + 굵게 (행 배경은 칠하지 않는다)
        private static void Flag(DataGridViewCell cell, bool outOfSpec)
        {
            cell.Style.ForeColor = outOfSpec ? ApcTheme.StatusText(StatusKind.Alarm) : Color.Empty;
            cell.Style.Font = outOfSpec ? ApcTheme.GetFont(FontStyle.Bold) : null;
        }
    }
}
