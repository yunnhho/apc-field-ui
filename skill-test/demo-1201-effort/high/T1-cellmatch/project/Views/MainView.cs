using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 배터리 모듈 셀 매칭 적층 화면(JudgeView에서 출발): 판정판(다음 자리 + 직전 셀 판정) → 스캔 줄(+ Primary 확정) → 모듈 정보 띠 →
    /// 적층 도식·전압 편차 막대 | 적층 셀 표(12자리). 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex CellIdFormat = new Regex(@"^CL-\d{6}-\d{6}$");
        private const string BoardTitle = "적층 도식 · 전압 편차(mV)";
        private const double ScaleHalfWidthV = 0.010;   // 막대 눈금: 기준 셀 전압 ±10 mV (매칭 범위의 두 배)
        private const double NoReferenceCenterV = 3.650;   // 기준 셀이 없을 때의 눈금 중앙(셀 전압 범위 가운데)

        /// <summary>자리에 올라간 셀 한 장(거부 셀 포함). 이 모듈의 상태는 이 배열 하나가 갖는다.</summary>
        private sealed class StackedCell
        {
            public StackedCell(string cellId, CellMeasurement measurement, CellVerdict verdict, DateTime scannedAt)
            {
                CellId = cellId;
                Measurement = measurement;
                Verdict = verdict;
                ScannedAt = scannedAt;
            }

            public string CellId { get; private set; }
            /// <summary>검사 이력이 없으면 null.</summary>
            public CellMeasurement Measurement { get; private set; }
            public CellVerdict Verdict { get; private set; }
            public DateTime ScannedAt { get; private set; }
        }

        private readonly IMainViewSource _source;
        private readonly StackedCell[] _stack = new StackedCell[CellJudge.SlotCount];
        private readonly HashSet<string> _scannedIds = new HashSet<string>();
        private CellMeasurement _reference;
        private StackedCell _lastPlaced;
        private bool _justRemoved, _confirmed;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _remove;
        private readonly ApcButton _confirm;
        private readonly Label _reason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly StackBoard _board = new StackBoard { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("배터리 모듈 셀 매칭 적층")
        {
            _source = source;
            _scan.Width = S(380);
            _remove = Button("거부 셀 뺐음", ApcButtonVariant.Normal, 150);
            _confirm = Button("모듈 적층 확정", ApcButtonVariant.Primary, 170);
            _strip.SetItems("모듈 시리얼", "기준 셀 전압(V)", "기준 셀 저항(mΩ)", "매칭 범위", "적층");
            _strip.SetValue("모듈 시리얼", source.ModuleSerial);
            _strip.SetValue("매칭 범위", "전압 ±" + CellJudge.DevMv(CellJudge.VoltageDevLimitMv).TrimStart('+') + " mV · 저항 ±" + CellJudge.Res(CellJudge.ResistanceDevLimitMohm) + " mΩ");
            BuildColumns();

            foreach (var scan in source.LoadScans())
            {
                if (RejectedIndex() >= 0 || NextIndex() < 0) break;
                Place(scan.CellId, scan.ScannedAt);
            }

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Warn, "다음 자리"),
                new ApcLampValue(StatusKind.Stop, "빈 자리"), new ApcLampValue(StatusKind.Alarm, "거부"));

            // Top 도킹은 나중에 Add한 것이 위 → 도식·표(Fill) 먼저, 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { Titled(BoardTitle, _board, legend), Titled("적층 셀", _grid) }, new[] { 34f, 66f }));
            Body.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            Body.Controls.Add(Row(Caption("셀 ID"), _scan, _remove, _confirm, _reason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
            RefreshAll();

            // 이벤트 연결은 화면 구성이 끝난 뒤에
            _scan.Scanned += (s, e) => e.Accepted = HandleScan(e.Code);
            _remove.Click += (s, e) => RemoveRejected();
            _confirm.Click += (s, e) => ConfirmModule();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 스캔과 자리 상태 ----

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        /// <summary>스캐너 한 건 처리. 반환값은 스캔 칸의 성공/실패 피드백(OK 셀만 성공).</summary>
        private bool HandleScan(string rawCode)
        {
            string code = rawCode.Trim();
            int rejected = RejectedIndex();
            if (!CellIdFormat.IsMatch(code)) { WarnAfterScan("셀 ID가 아닙니다 (CL-yyMMdd-nnnnnn): " + code); return false; }
            if (rejected >= 0) { WarnAfterScan((rejected + 1) + "번 자리의 거부 셀을 먼저 빼세요."); return false; }
            if (NextIndex() < 0) { WarnAfterScan(CellJudge.SlotCount + "장이 모두 쌓였습니다. 모듈 적층 확정을 누르세요."); return false; }

            var placed = Place(code, DateTime.Now);
            RefreshAll();
            if (placed.Verdict.IsOk) _scan.Clear();   // 거부된 코드는 그대로 선택된 채 두면 다음 스캔이 덮어쓴다
            return placed.Verdict.IsOk;
        }

        /// <summary>다음 빈 자리에 셀을 올리고 판정한다(거부여도 자리에 남는다). 첫 OK 셀이 기준 셀.</summary>
        private StackedCell Place(string cellId, DateTime scannedAt)
        {
            int index = NextIndex();
            var measurement = _source.FindCell(cellId);
            CellVerdict verdict;
            if (_scannedIds.Contains(cellId)) verdict = Rejected("이미 스캔한 셀", measurement);
            else if (measurement == null) verdict = Rejected("검사 이력 없음", null);
            else verdict = CellJudge.Judge(measurement, _reference);

            _scannedIds.Add(cellId);
            var placed = new StackedCell(cellId, measurement, verdict, scannedAt);
            _stack[index] = placed;
            _lastPlaced = placed;
            _justRemoved = false;
            if (index == 0 && verdict.IsOk) _reference = measurement;
            return placed;
        }

        private CellVerdict Rejected(string reason, CellMeasurement measurement)
        {
            var dev = measurement == null ? new CellVerdict("", "", 0m, 0m, false, false) : CellJudge.Judge(measurement, _reference);
            return new CellVerdict(reason, "", dev.VoltageDevMv, dev.ResistanceDevMohm, false, false);
        }

        private void RemoveRejected()
        {
            int index = RejectedIndex();
            if (index < 0) return;
            _stack[index] = null;
            _lastPlaced = null;
            _justRemoved = true;
            RefreshAll();
            _scan.Clear();
            _scan.Focus();
        }

        private void ConfirmModule()
        {
            decimal maxV = 0m, maxR = 0m;
            foreach (var cell in _stack)
            {
                if (cell == null || !cell.Verdict.IsOk) continue;
                maxV = Math.Max(maxV, Math.Abs(cell.Verdict.VoltageDevMv));
                maxR = Math.Max(maxR, Math.Abs(cell.Verdict.ResistanceDevMohm));
            }
            using (var dlg = new ConfirmStackDialog(_source.ModuleSerial, StackedCount(), CellJudge.SlotCount, maxV, maxR, RejectedIndex() + 1))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ConfirmModule(_source.ModuleSerial, dlg.OperatorBadge);
            }
            _confirmed = true;
            RefreshAll();
            ApcDialog.Alert(FindForm(), "모듈 " + _source.ModuleSerial + " 적층을 확정했습니다.");
        }

        /// <summary>거부 셀이 남아 있는 자리 번호(0부터), 없으면 -1.</summary>
        private int RejectedIndex()
        {
            for (int i = 0; i < _stack.Length; i++)
                if (_stack[i] != null && !_stack[i].Verdict.IsOk) return i;
            return -1;
        }

        /// <summary>다음에 셀을 올릴 빈 자리(0부터), 다 찼으면 -1.</summary>
        private int NextIndex()
        {
            for (int i = 0; i < _stack.Length; i++)
                if (_stack[i] == null) return i;
            return -1;
        }

        private int StackedCount()
        {
            int count = 0;
            foreach (var cell in _stack) if (cell != null && cell.Verdict.IsOk) count++;
            return count;
        }

        // ---- 화면 갱신 ----

        private void RefreshAll()
        {
            RefreshTable();
            RefreshBoard();
            RefreshStripAndPanel();
            RefreshButtons();
        }

        private StatusKind SlotKind(int i)
        {
            if (_stack[i] != null) return _stack[i].Verdict.IsOk ? StatusKind.Run : StatusKind.Alarm;
            return RejectedIndex() < 0 && i == NextIndex() ? StatusKind.Warn : StatusKind.Stop;
        }

        private string SlotWord(int i)
        {
            switch (SlotKind(i))
            {
                case StatusKind.Run: return i == 0 ? "OK · 기준" : "OK";
                case StatusKind.Alarm: return "거부";
                case StatusKind.Warn: return "빈 자리 · 다음";
                default: return "빈 자리";
            }
        }

        private void RefreshBoard()
        {
            double center = _reference == null ? NoReferenceCenterV : (double)_reference.VoltageV;
            double band = (double)CellJudge.VoltageDevLimitMv / 1000.0;
            if (_reference == null) _board.SetScale(center - ScaleHalfWidthV, center + ScaleHalfWidthV, double.NaN, double.NaN, double.NaN);
            else _board.SetScale(center - ScaleHalfWidthV, center + ScaleHalfWidthV, center, center - band, center + band);

            for (int i = 0; i < _stack.Length; i++)
            {
                _board.SetSlot(i + 1, SlotKind(i), (i + 1) + "  " + SlotWord(i));
                var cell = _stack[i];
                if (cell == null || cell.Measurement == null) _board.SetBar(i + 1, double.NaN, StatusKind.Stop, "");
                else _board.SetBar(i + 1, (double)cell.Measurement.VoltageV, cell.Verdict.VoltageNg ? StatusKind.Alarm : StatusKind.Run, CellJudge.DevMv(cell.Verdict.VoltageDevMv));
            }
        }

        private void BuildColumns()
        {
            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("slot", "자리");
            _grid.Columns.Add("cell", "셀 ID");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("volt", "전압(V)");
            _grid.Columns.Add("res", "내부저항(mΩ)");
            _grid.Columns.Add("vdev", "전압 편차(mV)");
            _grid.Columns.Add("rdev", "저항 편차(mΩ)");
            _grid.Columns.Add("verdict", "판정");
            int[] widths = { 0, 64, 190, 96, 96, 136, 140, 140, 0 };   // 0 = 자동(램프 열) 또는 남는 폭(판정, 긴 사유 글)
            for (int i = 0; i < widths.Length; i++)
            {
                var col = _grid.Columns[i];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                if (col is ApcLampColumn) continue;
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                if (widths[i] > 0) col.Width = S(widths[i]);
            }
            var verdict = _grid.Columns["verdict"];
            verdict.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            verdict.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void RefreshTable()
        {
            _grid.Rows.Clear();
            for (int i = 0; i < _stack.Length; i++)
            {
                var cell = _stack[i];
                string word = SlotWord(i);
                if (cell == null)
                {
                    _grid.Rows.Add(SlotKind(i), i + 1, "", "", "", "", "", "", word);
                    continue;
                }
                var m = cell.Measurement;
                var v = cell.Verdict;
                int row = _grid.Rows.Add(SlotKind(i), i + 1, cell.CellId, cell.ScannedAt.ToString("HH:mm:ss"),
                    m == null ? "" : CellJudge.Volt(m.VoltageV), m == null ? "" : CellJudge.Res(m.ResistanceMohm),
                    m == null ? "" : CellJudge.DevMv(v.VoltageDevMv), m == null ? "" : CellJudge.DevRes(v.ResistanceDevMohm),
                    v.IsOk ? word : word + " · " + v.Summary);
                if (v.IsOk) continue;
                Emphasize(_grid.Rows[row].Cells["verdict"]);
                if (v.VoltageNg) { Emphasize(_grid.Rows[row].Cells["volt"]); Emphasize(_grid.Rows[row].Cells["vdev"]); }
                if (v.ResistanceNg) { Emphasize(_grid.Rows[row].Cells["res"]); Emphasize(_grid.Rows[row].Cells["rdev"]); }
            }
        }

        /// <summary>기준 밖 셀: 알람 글자색 + 굵게(행 배경은 칠하지 않는다).</summary>
        private static void Emphasize(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void RefreshStripAndPanel()
        {
            _strip.SetValue("기준 셀 전압(V)", _reference == null ? "" : CellJudge.Volt(_reference.VoltageV));
            _strip.SetValue("기준 셀 저항(mΩ)", _reference == null ? "" : CellJudge.Res(_reference.ResistanceMohm));
            _strip.SetValue("적층", StackedCount() + " / " + CellJudge.SlotCount);

            int rejected = RejectedIndex(), next = NextIndex();
            if (rejected >= 0)
            {
                var cell = _stack[rejected];
                _judge.Text = "거부 · " + (rejected + 1) + "번 자리 셀 빼기";
                _judge.Status = StatusKind.Alarm;
                _judge.SubText = cell.CellId + " · " + cell.Verdict.Reason;
            }
            else if (_confirmed)
            {
                _judge.Text = "적층 확정 완료";
                _judge.Status = StatusKind.Run;
                _judge.SubText = _source.ModuleSerial + " · " + CellJudge.SlotCount + "장";
            }
            else if (next < 0)
            {
                _judge.Text = "적층 완료";
                _judge.Status = StatusKind.Run;
                _judge.SubText = CellJudge.SlotCount + " / " + CellJudge.SlotCount + " · 모듈 적층 확정을 누르세요";
            }
            else if (_lastPlaced != null)
            {
                int placedIndex = Array.IndexOf(_stack, _lastPlaced);
                var v = _lastPlaced.Verdict;
                _judge.Text = "OK · 다음 " + (next + 1) + "번 자리";
                _judge.Status = StatusKind.Run;
                _judge.SubText = placedIndex == 0
                    ? "1번 " + _lastPlaced.CellId + " · 기준 셀 " + CellJudge.Volt(_lastPlaced.Measurement.VoltageV) + " V, " + CellJudge.Res(_lastPlaced.Measurement.ResistanceMohm) + " mΩ"
                    : (placedIndex + 1) + "번 " + _lastPlaced.CellId + " · 편차 " + CellJudge.DevMv(v.VoltageDevMv) + " mV, " + CellJudge.DevRes(v.ResistanceDevMohm) + " mΩ";
            }
            else
            {
                _judge.Text = "다음 " + (next + 1) + "번 자리";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = _justRemoved ? "거부 셀을 뺐습니다 · 셀을 스캔하세요"
                    : next == 0 ? "셀을 스캔하세요 · 첫 셀이 기준 셀" : "셀을 스캔하세요";
            }
        }

        private void RefreshButtons()
        {
            int rejected = RejectedIndex();
            bool complete = rejected < 0 && NextIndex() < 0;
            _remove.Enabled = rejected >= 0;
            _confirm.Enabled = complete && !_confirmed;
            _reason.ForeColor = rejected >= 0 ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
            if (rejected >= 0) _reason.Text = (rejected + 1) + "번 자리 거부 셀을 빼야 스캔·확정할 수 있습니다";
            else if (_confirmed) _reason.Text = "";
            else if (!complete) _reason.Text = CellJudge.SlotCount + "장을 모두 쌓아야 확정할 수 있습니다 (" + StackedCount() + " / " + CellJudge.SlotCount + ")";
            else _reason.Text = "";
        }
    }
}
