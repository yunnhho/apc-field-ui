using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 셀 매칭 적층 화면(JudgeView 골격): 판정판 + 다음 자리 → 스캔 줄 → 모듈 정보 → 적층 도식·편차 막대 | 적층 셀 표.
    /// 스캔 한 건마다 검사 이력 값으로 판정해 자리에 놓는다. 거부 셀은 자리에 남고, 빼기 전에는 스캔·확정이 막힌다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex CellIdFormat = new Regex(@"^CL-\d{6}-\d{6}$");

        private readonly IMainViewSource _source;
        private readonly List<StackedCell> _cells = new List<StackedCell>();   // 자리 순서. 거부 셀이 있으면 마지막 하나

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _next = new ApcValueCard { Title = "다음 적층 자리", Unit = "/ " + StackSpec.SlotCount, Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = 300 };
        private readonly ApcButton _remove = Button("거부 셀 빼기", ApcButtonVariant.Normal, 150);
        private readonly ApcButton _confirm = Button("적층 확정", ApcButtonVariant.Primary, 150);
        private readonly Label _reason = Caption("");
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly StackBoard _board = new StackBoard();
        private readonly ApcGrid _grid = new ApcGrid { ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("셀 매칭 적층")
        {
            _source = source;
            _scan.Width = S(300);
            _judge.Margin = new Padding(0, 0, S(12), 0);

            _info.SetItems("모듈 시리얼", "제품", "기준 셀 전압(V)", "적층(장)");
            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("slot", "자리");
            _grid.Columns.Add("id", "셀 ID");
            _grid.Columns.Add("v", "전압(V)");
            _grid.Columns.Add("r", "내부저항(mΩ)");
            _grid.Columns.Add("dv", "전압 편차(mV)");
            _grid.Columns.Add("dr", "저항 편차(mΩ)");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("verdict", "판정");
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            var verdict = _grid.Columns["verdict"];
            verdict.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글자 열 하나만 Fill
            verdict.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Alarm, "거부"),
                new ApcLampValue(StatusKind.Warn, "다음 자리"), new ApcLampValue(StatusKind.Stop, "빈 자리"));

            foreach (var rec in source.ScanHistory()) Place(rec);   // 이미 지그에 놓인 셀(같은 판정 경로)

            // Fill 먼저, Top 줄은 아래쪽 것부터
            Body.Controls.Add(FillColumns(new Control[]
            {
                Titled("적층 지그 · 편차 ±" + StackSpec.VoltageDevMaxMv.ToString("0.0") + " mV", _board, legend),
                Titled("적층 셀", _grid)
            }, new[] { 36f, 64f }));
            Body.Controls.Add(Columns(_info.Height, new Control[] { _info }));
            Body.Controls.Add(Row(Caption("셀 스캔"), _scan, _remove, _confirm, _reason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _next }, new[] { 75f, 25f }));
            Reload();

            _scan.Scanned += OnScanned;   // 이벤트는 마지막에
            _remove.Click += (s, e) => RemoveRejected();
            _confirm.Click += (s, e) => ConfirmStack();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private bool Connected { get { return _source.PlcConnected && _source.SapConnected; } }

        private int AcceptedCount { get { return _cells.Count(c => c.Verdict.Ok); } }

        private StackedCell Pending { get { return _cells.Count > 0 && !_cells[_cells.Count - 1].Verdict.Ok ? _cells[_cells.Count - 1] : null; } }

        private CellMeasurement Reference { get { return _cells.Count > 0 && _cells[0].Verdict.Ok ? _cells[0].Record.Measurement : null; } }

        private StackedCell Place(ScanRecord rec)
        {
            bool duplicate = _cells.Any(c => c.Record.CellId == rec.CellId);
            var cell = new StackedCell(_cells.Count + 1, rec, StackSpec.Judge(rec.Measurement, Reference, duplicate));
            _cells.Add(cell);
            return cell;
        }

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private string ScanBlockReason()
        {
            if (!Connected) return "통신이 끊겨 스캔할 수 없습니다. PLC·SAP 연결을 확인하세요.";
            if (Pending != null) return "거부 셀(자리 " + Pending.Slot + ")을 먼저 빼세요.";
            if (AcceptedCount >= StackSpec.SlotCount) return StackSpec.SlotCount + "장 적층이 끝났습니다. 모듈 적층 확정을 누르세요.";
            return null;
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            string block = ScanBlockReason();
            if (block != null) { e.Accepted = false; WarnAfterScan(block); return; }
            if (!CellIdFormat.IsMatch(code)) { e.Accepted = false; WarnAfterScan("셀 ID(CL-yyMMdd-nnnnnn)가 아닙니다: " + code); return; }
            var measurement = _source.FindCell(code);
            if (measurement == null) { e.Accepted = false; WarnAfterScan("검사 이력에 없는 셀입니다: " + code); return; }

            var cell = Place(new ScanRecord(code, measurement, DateTime.Now));
            e.Accepted = cell.Verdict.Ok;   // 거부는 빨간 깜빡임 + 경보음, 사유는 판정판에
            Reload();
        }

        private void RemoveRejected()
        {
            var pending = Pending;
            if (pending == null) return;
            string message = "자리 " + pending.Slot + "의 거부 셀 " + pending.Record.CellId + "을(를) 지그에서 뺐습니까?";
            if (!ApcDialog.Confirm(FindForm(), message, "뺐음", ApcButtonVariant.Primary)) return;
            _cells.Remove(pending);
            Reload();
        }

        private void ConfirmStack()
        {
            if (ConfirmBlockReason() != null) return;
            var ok = _cells.Where(c => c.Verdict.Ok).ToList();
            decimal maxV = ok.Max(c => Math.Abs(c.Verdict.VoltageDevMv ?? 0m));
            decimal maxR = ok.Max(c => Math.Abs(c.Verdict.ResistanceDev ?? 0m));
            string serial = _source.ModuleSerial;
            using (var dlg = new ConfirmStackDialog(serial, ok.Count, maxV.ToString("0.0"), maxR.ToString("0.00"), Pending != null))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (!_source.SaveStack(serial, dlg.OperatorBadge, ok.Count, maxV, maxR))
                {
                    ApcDialog.Warn(FindForm(), "적층 확정을 저장하지 못했습니다. 통신을 확인하세요.");
                    return;
                }
            }
            ApcDialog.Alert(FindForm(), serial + " 적층을 확정했습니다.");
            _cells.Clear();
            Reload();
        }

        private string ConfirmBlockReason()
        {
            if (!Connected) return "통신 끊김 · 스캔·확정 불가";
            if (Pending != null) return "거부 셀 자리 " + Pending.Slot + " · 빼기 전 스캔·확정 불가";
            if (AcceptedCount < StackSpec.SlotCount) return "적층 " + AcceptedCount + "/" + StackSpec.SlotCount + " · 12장 후 확정";
            return null;
        }

        private void Reload()
        {
            ShowJudge();
            ShowInfo();
            ShowBoard();
            ShowTable();
            string reason = ConfirmBlockReason();
            _confirm.Enabled = reason == null;
            _reason.Text = reason ?? "";
            _remove.Enabled = Pending != null;
        }

        private void ShowJudge()
        {
            int accepted = AcceptedCount;
            bool complete = accepted >= StackSpec.SlotCount;
            _next.Value = complete ? "완료" : (accepted + 1).ToString();
            _next.Unit = complete ? "" : "/ " + StackSpec.SlotCount;
            _next.Status = Connected ? StatusKind.Run : StatusKind.Stop;

            if (!Connected)
            {
                _judge.Text = "통신 끊김";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = (!_source.PlcConnected && !_source.SapConnected ? "PLC · SAP" : (!_source.PlcConnected ? "PLC" : "SAP")) + " 응답 없음";
                return;
            }
            if (_cells.Count == 0)
            {
                _judge.Text = "READY";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = "자리 1 · 첫 셀을 스캔하세요";
                return;
            }
            var last = _cells[_cells.Count - 1];
            _judge.Text = last.Verdict.Ok ? "OK" : "거부";
            _judge.Status = last.Verdict.Ok ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = "자리 " + last.Slot + " · " + (last.Verdict.Ok ? last.Record.CellId : last.Verdict.Reason);
        }

        private void ShowInfo()
        {
            var reference = Reference;
            _info.SetValue("모듈 시리얼", _source.ModuleSerial);
            _info.SetValue("제품", _source.ProductName);
            _info.SetValue("기준 셀 전압(V)", reference == null ? "" : StackSpec.VoltageText(reference.Voltage));
            _info.SetValue("적층(장)", AcceptedCount + "/" + StackSpec.SlotCount);
        }

        private void ShowBoard()
        {
            for (int i = 0; i < StackSpec.SlotCount; i++)
            {
                StackedCell cell = i < _cells.Count ? _cells[i] : null;
                if (cell != null)
                {
                    bool ok = cell.Verdict.Ok;
                    decimal? dev = cell.Verdict.VoltageDevMv;
                    _board.SetSlot(i, (i + 1) + "  " + (ok ? "OK" : "거부"), ok ? StatusKind.Run : StatusKind.Alarm,
                        dev.HasValue ? (double)dev.Value : double.NaN, "",
                        cell.Verdict.VoltageDeviation || cell.Verdict.VoltageRange ? StatusKind.Alarm : StatusKind.Run);
                }
                else if (i == _cells.Count && Pending == null)
                    _board.SetSlot(i, (i + 1) + "  다음", StatusKind.Warn, double.NaN, "", StatusKind.Stop);
                else
                    _board.SetSlot(i, (i + 1) + "  빈 자리", StatusKind.Stop, double.NaN, "", StatusKind.Stop);
            }
        }

        private void ShowTable()
        {
            _grid.Rows.Clear();
            for (int i = 0; i < StackSpec.SlotCount; i++)
            {
                int slot = i + 1;
                if (i >= _cells.Count)
                {
                    _grid.Rows.Add(i == _cells.Count && Pending == null ? StatusKind.Warn : StatusKind.Stop, slot, "", "", "", "", "", "",
                        i == _cells.Count && Pending == null ? "다음" : "빈 자리");
                    continue;
                }
                var cell = _cells[i];
                var v = cell.Verdict;
                var m = cell.Record.Measurement;
                int row = _grid.Rows.Add(v.Ok ? StatusKind.Run : StatusKind.Alarm, slot, cell.Record.CellId,
                    StackSpec.VoltageText(m.Voltage), StackSpec.ResistanceText(m.Resistance),
                    v.VoltageDevMv.HasValue ? StackSpec.VoltageDevText(v.VoltageDevMv.Value) : "",
                    v.ResistanceDev.HasValue ? StackSpec.ResistanceDevText(v.ResistanceDev.Value) : "",
                    cell.Record.At.ToString("HH:mm:ss"), v.Ok ? "OK" : "거부 · " + v.Brief);
                Mark(row, "id", v.Duplicate);
                Mark(row, "v", v.VoltageRange);
                Mark(row, "r", v.ResistanceRange);
                Mark(row, "dv", v.VoltageDeviation);
                Mark(row, "dr", v.ResistanceDeviation);
            }
        }

        // 기준 밖 칸: 경고색 글자 + 굵게(줄 배경은 칠하지 않는다)
        private void Mark(int row, string column, bool bad)
        {
            if (!bad) return;
            var style = _grid.Rows[row].Cells[column].Style;
            style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }
    }
}
